import { randomBytes } from 'node:crypto'
import { constants } from 'node:fs'
import { access, readFile, writeFile } from 'node:fs/promises'
import { createServer } from 'node:net'
import { createInterface } from 'node:readline/promises'
import { stdin, stdout } from 'node:process'
import { parseEnv } from 'node:util'
import { fileURLToPath } from 'node:url'
import { dirname, join } from 'node:path'

const root = dirname(dirname(fileURLToPath(import.meta.url)))
const envPath = join(root, 'infra', '.env')
const settingsPath = join(root, '.vscode', 'connection.local.json')

async function exists(path) {
  try { await access(path, constants.F_OK); return true } catch (error) {
    if (error.code === 'ENOENT') return false
    throw error
  }
}
async function freePort() {
  return new Promise((resolve, reject) => {
    const server = createServer()
    server.once('error', reject)
    server.listen(0, '127.0.0.1', () => {
      const port = server.address().port
      server.close(error => error ? reject(error) : resolve(port))
    })
  })
}

try {
  if (!(await exists(envPath))) {
    if (!stdin.isTTY) throw new Error('Crie infra/.env usando infra/.env.example e aceite a licença do SQL Server antes de iniciar.')
    const terminal = createInterface({ input: stdin, output: stdout })
    let answer
    try {
      stdout.write('O debug usa SQL Server Developer em um container local. Leia os termos: https://www.microsoft.com/sql-server/sql-server-downloads\n')
      answer = await terminal.question('Você aceita a licença para criar a configuração local? [s/N] ')
    } finally { terminal.close() }
    if (!/^s(im)?$/i.test(answer.trim())) throw new Error('A configuração não foi criada. Para continuar, aceite a licença e tente novamente.')
    const port = await freePort()
    const password = `Dev!aA1${randomBytes(24).toString('hex')}`
    await writeFile(envPath, `ACCEPT_EULA=Y\nMSSQL_SA_PASSWORD=${password}\nSQL_PORT=${port}\n`, { flag: 'wx', mode: 0o600 })
    stdout.write(`Configuração local criada em infra/.env. Porta SQL escolhida: ${port}.\n`)
  }
  const env = parseEnv((await readFile(envPath, 'utf8')).replace(/^\uFEFF/, ''))
  if (env.ACCEPT_EULA !== 'Y' || !env.MSSQL_SA_PASSWORD || !/^[0-9]+$/.test(env.SQL_PORT ?? '') || Number(env.SQL_PORT) < 1 || Number(env.SQL_PORT) > 65535) {
    throw new Error('Verifique ACCEPT_EULA=Y, MSSQL_SA_PASSWORD e SQL_PORT em infra/.env.')
  }
  // SQL Server connection string values may contain semicolons or quotation marks.
  const password = `"${env.MSSQL_SA_PASSWORD.replaceAll('"', '""')}"`
  const connection = `Server=127.0.0.1,${env.SQL_PORT};Database=CommerceManagerDev;User Id=sa;Password=${password};Encrypt=True;TrustServerCertificate=True`
  // This file is generated for the debugger, ignored by Git, and is only used as a fallback.
  await writeFile(settingsPath, JSON.stringify({ ConnectionStrings: { CommerceManager: connection } }, null, 2) + '\n', { mode: 0o600 })
  stdout.write('Conexão local preparada para o debug.\n')
} catch (error) {
  console.error(`Preparação do debug: ${error.message}`)
  process.exitCode = 1
}

