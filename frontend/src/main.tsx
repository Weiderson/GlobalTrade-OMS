import { Activity } from 'lucide-react'
import { StrictMode, useEffect, useState, type FormEvent } from 'react'
import { createRoot } from 'react-dom/client'
import { OrderPanel } from './OrderPanel'
import './index.css'

type Account = {
  name: string
  brlBalance: number
  usdAvailable: number
  usdReserved: number
}

type Exchange = { amountBrl: number; amountUsd: number }

const demoHeaders = { 'X-Demo-Account': 'demo' }
const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const usd = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'USD' })

async function loadAccount(signal?: AbortSignal): Promise<Account> {
  const response = await fetch('/api/account', { headers: demoHeaders, signal })
  if (!response.ok) throw new Error('Não foi possível consultar o saldo.')
  return response.json()
}

function App() {
  const [account, setAccount] = useState<Account>()
  const [amount, setAmount] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [exchange, setExchange] = useState<Exchange>()

  useEffect(() => {
    const controller = new AbortController()
    loadAccount(controller.signal)
      .then(setAccount)
      .catch(() => {
        if (!controller.signal.aborted) setError('Não foi possível consultar o saldo.')
      })
    return () => controller.abort()
  }, [])

  async function convert(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy || !account) return

    setError('')
    setExchange(undefined)
    if (!/^\d+(?:[.,]\d{1,2})?$/.test(amount.trim())) {
      setError('Informe um valor com até duas casas decimais.')
      return
    }

    setBusy(true)
    try {
      const response = await fetch('/api/exchanges', {
        method: 'POST',
        headers: { ...demoHeaders, 'Content-Type': 'application/json' },
        body: JSON.stringify({ amountBrl: Number(amount.trim().replace(',', '.')) }),
      })

      if (response.status === 409) {
        setError('O saldo disponível não permite esta conversão.')
        return
      }
      if (response.status === 400) {
        setError('Informe um valor que renda pelo menos US$ 0,01.')
        return
      }
      if (!response.ok) throw new Error()

      const completed: Exchange = await response.json()
      setExchange(completed)
      setAmount('')
    } catch {
      setError('Não foi possível confirmar a conversão. Confira o saldo antes de tentar novamente.')
    } finally {
      try {
        setAccount(await loadAccount())
      } catch {
        setAccount(undefined)
      }
      setBusy(false)
    }
  }

  async function syncAccount() {
    try {
      setAccount(await loadAccount())
    } catch {
      // Keep the latest known balance when a background refresh fails.
    }
  }

  async function refresh() {
    setBusy(true)
    setError('')
    try {
      setAccount(await loadAccount())
    } catch {
      setError('Não foi possível consultar o saldo.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="min-h-screen bg-slate-950 text-slate-100">
      <header className="border-b border-slate-800">
        <div className="mx-auto flex max-w-3xl items-center gap-3 px-5 py-5 font-semibold">
          <Activity aria-hidden="true" className="h-5 w-5 text-emerald-400" />
          GlobalTrade OMS
        </div>
      </header>
      <main className="mx-auto max-w-3xl space-y-8 px-5 py-10">
        <section aria-labelledby="account-title">
          <h1 id="account-title" className="text-3xl font-semibold">{account?.name ?? 'Conta demo'}</h1>
          {account ? (
            <dl className="mt-5 grid gap-3 sm:grid-cols-2">
              <div className="rounded-xl border border-slate-800 bg-slate-900 p-5">
                <dt className="text-sm text-slate-300">Saldo em reais</dt>
                <dd className="mt-1 text-xl font-semibold">{brl.format(account.brlBalance)}</dd>
              </div>
              <div className="rounded-xl border border-slate-800 bg-slate-900 p-5">
                <dt className="text-sm text-slate-300">Dólares disponíveis</dt>
                <dd className="mt-1 text-xl font-semibold">{usd.format(account.usdAvailable)}</dd>
                <dd className="mt-1 text-sm text-slate-300">{usd.format(account.usdReserved)} reservados</dd>
              </div>
            </dl>
          ) : (
            <button type="button" onClick={refresh} disabled={busy} className="mt-4 text-emerald-300 underline">
              Atualizar saldo
            </button>
          )}
        </section>
        <section aria-labelledby="exchange-title" className="rounded-xl border border-slate-800 bg-slate-900 p-5">
          <h2 id="exchange-title" className="text-lg font-medium">Converter reais em dólares</h2>
          <p className="mt-1 text-sm text-slate-300">Taxa simulada com spread de 0,5%.</p>
          <form onSubmit={convert} className="mt-5 space-y-2">
            <label htmlFor="amount" className="block text-sm font-medium">Valor em BRL</label>
            <div className="flex flex-wrap gap-2">
              <input id="amount" inputMode="decimal" required value={amount}
                onChange={(event) => setAmount(event.target.value)}
                className="w-full rounded-md border border-slate-600 bg-slate-950 px-3 py-2 sm:w-48" />
              <button disabled={busy || !account} className="rounded-md bg-emerald-400 px-4 py-2 font-semibold text-slate-950 disabled:opacity-50">
                {busy ? 'Aguarde…' : 'Converter'}
              </button>
            </div>
          </form>
          {error && <p role="alert" className="mt-4 text-rose-300">{error}</p>}
          {exchange && (
            <p role="status" className="mt-4 text-emerald-300">
              {brl.format(exchange.amountBrl)} convertidos em {usd.format(exchange.amountUsd)}.
            </p>
          )}
        </section>
        <OrderPanel headers={demoHeaders} canTrade={Boolean(account)} onChanged={syncAccount} />
      </main>
    </div>
  )
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
