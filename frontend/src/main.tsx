import { Activity } from 'lucide-react'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'

const symbols = ['AAPL', 'NVDA', 'MSFT', 'VOO', 'AMZN']

function App() {
  return (
    <div className="min-h-screen bg-slate-950 text-slate-100">
      <header className="border-b border-slate-800">
        <div className="mx-auto flex max-w-5xl items-center gap-3 px-5 py-5 font-semibold">
          <Activity aria-hidden="true" className="h-5 w-5 text-emerald-400" />
          GlobalTrade OMS
        </div>
      </header>
      <main className="mx-auto max-w-5xl px-5 py-10">
        <h1 className="text-3xl font-semibold tracking-tight">Painel de mercado</h1>
        <p className="mt-3 max-w-prose text-slate-300">
          Cotações, saldos e negociação estarão disponíveis após a integração com a API.
        </p>
        <section aria-labelledby="market-title" className="mt-8 rounded-xl border border-slate-800 bg-slate-900">
          <h2 id="market-title" className="border-b border-slate-800 px-5 py-4 text-lg font-medium">
            Ativos previstos
          </h2>
          <ul className="grid gap-px overflow-hidden rounded-b-xl bg-slate-800 sm:grid-cols-5">
            {symbols.map((symbol) => (
              <li key={symbol} className="bg-slate-900 px-5 py-4 font-mono text-sm text-emerald-300">
                {symbol}
              </li>
            ))}
          </ul>
        </section>
      </main>
    </div>
  )
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
