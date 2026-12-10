import { StrictMode, useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { createRoot } from 'react-dom/client'
import { AboutPage } from './AboutPage'
import { OrderPanel } from './OrderPanel'
import { clearRequestKey, getRequestKey } from './requestKeys'
import { SiteLayout } from './SiteLayout'
import './index.css'

type Account = {
  name: string
  brlBalance: number
  usdAvailable: number
  usdReserved: number
}

type Exchange = { amountBrl: number; amountUsd: number }

const demoHeaders = { 'X-Demo-Account': 'demo' }
const exchangesPath = '/api/exchanges'
const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const usd = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'USD' })

async function loadAccount(signal?: AbortSignal): Promise<Account> {
  const response = await fetch('/api/account', { headers: demoHeaders, signal })
  if (!response.ok) throw new Error('Não foi possível consultar o saldo.')
  return response.json()
}

function Dashboard() {
  const [account, setAccount] = useState<Account>()
  const [amount, setAmount] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [exchange, setExchange] = useState<Exchange>()
  const accountRequest = useRef<AbortController>(null)

  const syncAccount = useCallback(async (showError = false) => {
    accountRequest.current?.abort()
    const controller = new AbortController()
    accountRequest.current = controller
    try {
      const updated = await loadAccount(controller.signal)
      if (!controller.signal.aborted) setAccount(updated)
    } catch {
      if (!controller.signal.aborted && showError) setError('Não foi possível consultar o saldo.')
    } finally {
      if (accountRequest.current === controller) accountRequest.current = null
    }
  }, [])

  useEffect(() => {
    void syncAccount(true)
    return () => accountRequest.current?.abort()
  }, [syncAccount])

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
    accountRequest.current?.abort()
    const body = JSON.stringify({ amountBrl: Number(amount.trim().replace(',', '.')) })
    try {
      const response = await fetch(exchangesPath, {
        method: 'POST',
        headers: { ...demoHeaders, 'Content-Type': 'application/json', 'Idempotency-Key': getRequestKey(exchangesPath, body) },
        body,
      })

      if (response.status === 400 || response.status === 409) clearRequestKey(exchangesPath, body)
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
      clearRequestKey(exchangesPath, body)
      setExchange(completed)
      setAmount('')
    } catch {
      setError('Não foi possível confirmar a conversão. Tente novamente com o mesmo valor.')
    } finally {
      await syncAccount()
      setBusy(false)
    }
  }

  async function refresh() {
    setBusy(true)
    setError('')
    await syncAccount(true)
    setBusy(false)
  }

  return (
    <div className="space-y-8">
      <section aria-labelledby="account-title">
        <h1 id="account-title" className="text-3xl font-semibold">{account?.name ?? 'Conta demo'}</h1>
        {account ? (
          <dl className="mt-5 grid gap-3 sm:grid-cols-2">
            <div className="rounded-xl border border-slate-800 bg-slate-900 p-5">
              <dt className="text-sm text-slate-300">Saldo em reais</dt>
              <dd className="mt-1 text-xl font-semibold">{brl.format(account.brlBalance)}</dd>
              <dd className="mt-1 text-sm text-slate-300">A conta demo repõe até R$ 10.000 quando o saldo fica abaixo de R$ 1.000.</dd>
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
        <form noValidate onSubmit={convert} className="mt-5 space-y-2">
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
    </div>
  )
}

const isAboutPage = /^\/sobre\/?$/.test(window.location.pathname)
if (isAboutPage) document.title = 'Sobre o GlobalTrade-OMS'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <SiteLayout isAboutPage={isAboutPage}>
      {isAboutPage ? <AboutPage /> : <Dashboard />}
    </SiteLayout>
  </StrictMode>,
)
