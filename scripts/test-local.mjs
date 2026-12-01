import { spawn, spawnSync } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { createInterface } from 'node:readline/promises'

const image = 'mcr.microsoft.com/mssql/server:2022-CU11-ubuntu-22.04'
const name = `commerce-tests-${randomBytes(8).toString('hex')}`
const password = `Test-${randomBytes(24).toString('hex')}aA1!`
const env = { ...process.env, MSSQL_SA_PASSWORD: password, SQLCMDPASSWORD: password }
function docker(args, options = {}) {
  return spawnSync('docker', args, { encoding: 'utf8', env, ...options })
}
let accepted = process.env.ACCEPT_EULA === 'Y'
try { accepted ||= /^\s*ACCEPT_EULA\s*=\s*['"]?Y['"]?\s*$/m.test(readFileSync(new URL('../infra/.env', import.meta.url), 'utf8')) } catch { /* optional local configuration */ }
if (!accepted) {
  if (!process.stdin.isTTY) throw new Error('Aceite a licença do SQL Server Developer e defina ACCEPT_EULA=Y para executar os testes.')
  const prompt = createInterface({ input: process.stdin, output: process.stdout })
  const answer = await prompt.question('Você aceita a licença do SQL Server Developer para testes locais? [s/N] ')
  prompt.close()
  if (!/^s(im)?$/i.test(answer.trim())) process.exit(1)
}
const run = docker(['run', '-d', '--rm', '--name', name, '-e', 'ACCEPT_EULA=Y', '-e', 'MSSQL_PID=Developer', '-e', 'MSSQL_SA_PASSWORD', '-p', '127.0.0.1::1433', image])
if (run.status !== 0) throw new Error(`Não foi possível iniciar o SQL Server de testes: ${run.stderr || run.error?.message}`)
try {
  const portResult = docker(['port', name, '1433/tcp'])
  const match = portResult.stdout.match(/127\.0\.0\.1:(\d+)/)
  if (portResult.status !== 0 || !match) throw new Error('Não foi possível identificar a porta do SQL Server de testes.')
  console.log('Aguardando o SQL Server de testes...')
  let ready = false
  for (let attempt = 0; attempt < 90; attempt++) {
    for (const tool of ['/opt/mssql-tools18/bin/sqlcmd', '/opt/mssql-tools/bin/sqlcmd']) {
      const args = ['exec', '-e', 'SQLCMDPASSWORD', name, tool, '-S', 'localhost', '-U', 'sa', '-Q', 'SELECT 1', '-b']
      if (tool.includes('tools18')) args.push('-C')
      if (docker(args).status === 0) { ready = true; break }
    }
    if (ready) break
    await new Promise(resolve => setTimeout(resolve, 2000))
  }
  if (!ready) throw new Error('O SQL Server de testes não ficou pronto em três minutos.')
  const connection = `Server=127.0.0.1,${match[1]};Database=CommerceManagerTests;User Id=sa;Password=${password};TrustServerCertificate=True;Encrypt=True`
  console.log('Executando testes no banco temporário CommerceManagerTests...')
  const result = await new Promise((resolve, reject) => {
    const child = spawn('dotnet', ['test', 'CommerceManager.slnx', ...process.argv.slice(2)], { stdio: 'inherit', env: { ...process.env, COMMERCE_TEST_CONNECTION: connection, COMMERCE_TEST_DISPOSABLE_SERVER: '1' } })
    child.on('error', reject)
    child.on('exit', (code, signal) => resolve(code ?? (signal ? 1 : 0)))
  })
  process.exitCode = result
} finally {
  const stopped = docker(['stop', '-t', '5', name])
  if (stopped.status !== 0) { console.error(`Não foi possível remover o container de testes ${name}: ${stopped.stderr}`); process.exitCode = 1 }
}
