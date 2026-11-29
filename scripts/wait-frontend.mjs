import { setTimeout as delay } from 'node:timers/promises'

const url = 'http://localhost:5173/'
for (let attempt = 0; attempt < 60; attempt++) {
  try {
    const response = await fetch(url, { signal: AbortSignal.timeout(1000) })
    if (response.ok && (await response.text()).includes('/src/main.tsx')) {
      console.log(`Frontend pronto em ${url}`)
      process.exit(0)
    }
  } catch { /* O Vite ainda está iniciando. */ }
  await delay(500)
}
console.error(`O frontend não respondeu em ${url}. Verifique a saída do Vite e se a porta 5173 está livre.`)
process.exit(1)
