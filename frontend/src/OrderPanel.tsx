import { useEffect, useEffectEvent, useRef, useState, type FormEvent } from 'react'
import { OrderAuditDialog, orderStatusLabels, type OrderStatus } from './OrderAuditDialog'
import { clearRequestKey, getRequestKey } from './requestKeys'
import { useMarketUpdates, type MarketQuote } from './useMarketUpdates'

type Order = {
  id: string
  symbol: string
  quantity: number
  reservedUsd: number
  status: OrderStatus
}

const symbols = ['AAPL', 'NVDA', 'MSFT', 'VOO', 'AMZN']
const usd = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'USD' })
const quoteTime = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'medium' })
const ordersPath = '/api/orders'
const quoteMaxAgeMs = 60_000

type Props = { headers: Record<string, string>; canTrade: boolean; onChanged: () => Promise<void> }

async function loadOrders(headers: Props['headers'], signal?: AbortSignal): Promise<Order[]> {
  const response = await fetch(ordersPath, { headers, signal })
  if (!response.ok) throw new Error()
  return response.json()
}

export function OrderPanel({ headers, canTrade, onChanged }: Props) {
  const [orders, setOrders] = useState<Order[]>([])
  const [symbol, setSymbol] = useState(symbols[0])
  const [quantity, setQuantity] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [latest, setLatest] = useState('')
  const [quotes, setQuotes] = useState<Record<string, MarketQuote>>({})
  const [auditId, setAuditId] = useState<string>()
  const [now, setNow] = useState(Date.now)
  const pendingList = useRef<AbortController>(null)
  const selectedQuote = quotes[symbol]
  const quotedAt = selectedQuote && Date.parse(selectedQuote.quotedAt)
  const quoteIsStale = quotedAt !== undefined && now - quotedAt >= quoteMaxAgeMs
  const auditedOrder = orders.find((entry) => entry.id === auditId)

  const connected = useMarketUpdates(
    (quote) => setQuotes((current) => {
      const previous = current[quote.symbol]
      if (previous?.isSimulated === quote.isSimulated &&
          Date.parse(previous.quotedAt) > Date.parse(quote.quotedAt)) return current
      return { ...current, [quote.symbol]: quote }
    }),
    () => void syncOrders(),
    () => void syncOrders(),
  )

  async function syncOrders() {
    pendingList.current?.abort()
    const controller = new AbortController()
    pendingList.current = controller
    try {
      const updated = await loadOrders(headers, controller.signal)
      if (!controller.signal.aborted) {
        setOrders(updated)
        await onChanged()
      }
    } catch {
      if (!controller.signal.aborted) setError('Não foi possível consultar as ordens.')
    } finally {
      if (pendingList.current === controller) pendingList.current = null
    }
  }

  const loadInitialOrders = useEffectEvent(() => void syncOrders())

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [])

  useEffect(() => {
    loadInitialOrders()
    return () => pendingList.current?.abort()
  }, [headers])

  async function refresh() {
    setBusy(true)
    setError('')
    try {
      await syncOrders()
    } catch {
      setError('Não foi possível consultar as ordens.')
    } finally {
      setBusy(false)
    }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy || !canTrade) return
    setError('')
    setLatest('')

    if (!/^\d+(?:[,.]\d{1,6})?$/.test(quantity.trim())) {
      setError('Informe uma quantidade com até seis casas decimais.')
      return
    }

    setBusy(true)
    const body = JSON.stringify({ symbol, quantity: Number(quantity.trim().replace(',', '.')) })
    try {
      const response = await fetch(ordersPath, {
        method: 'POST',
        headers: { ...headers, 'Content-Type': 'application/json', 'Idempotency-Key': getRequestKey(ordersPath, body) },
        body,
      })

      if (response.status === 400 || response.status === 409) clearRequestKey(ordersPath, body)
      if (response.status === 409) {
        setError('Saldo em dólares insuficiente para reservar a ordem.')
        return
      }
      if (response.status === 400) {
        setError('Informe uma quantidade válida que totalize pelo menos US$ 0,01.')
        return
      }
      if (response.status !== 202) throw new Error()

      const created: Order = await response.json()
      clearRequestKey(ordersPath, body)
      setOrders((current) => current.some((order) => order.id === created.id && order.status !== 'Pending')
        ? current
        : [created, ...current.filter((order) => order.id !== created.id)])
      setQuantity('')
      setLatest('Ordem recebida.')
      await syncOrders()
    } catch {
      setError('Não foi possível confirmar a ordem. Tente novamente com os mesmos dados.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <section aria-labelledby="orders-title" className="rounded-xl border border-slate-800 bg-slate-900 p-5">
      <h2 id="orders-title" className="text-lg font-medium">Comprar ativos</h2>
      <p className="mt-1 text-sm text-slate-300">O saldo é reservado ao enviar a ordem.</p>
      <p role="status" className="mt-2 text-sm text-slate-300">
        {connected ? 'Atualização automática conectada' : 'Atualização automática indisponível'}
      </p>
      {selectedQuote && (
        <p className="mt-1 text-sm text-slate-300">
          {selectedQuote.symbol} {usd.format(selectedQuote.priceUsd)} · {' '}
          {selectedQuote.isSimulated ? 'Modo simulado' : connected && !quoteIsStale ? 'Tempo real' : 'Fonte externa'} · {' '}
          <time dateTime={selectedQuote.quotedAt}>{quoteTime.format(new Date(selectedQuote.quotedAt))}</time>
          {quoteIsStale && <span className="text-amber-300"> · Cotação desatualizada</span>}
        </p>
      )}
      <form noValidate onSubmit={submit} className="mt-5 flex flex-wrap items-end gap-3">
        <label className="grid gap-1 text-sm font-medium">
          Ativo
          <select value={symbol} onChange={(event) => setSymbol(event.target.value)}
            className="rounded-md border border-slate-600 bg-slate-950 px-3 py-2">
            {symbols.map((item) => <option key={item}>{item}</option>)}
          </select>
        </label>
        <label className="grid gap-1 text-sm font-medium">
          Quantidade
          <input value={quantity} onChange={(event) => setQuantity(event.target.value)} inputMode="decimal" required
            className="w-36 rounded-md border border-slate-600 bg-slate-950 px-3 py-2" />
        </label>
        <button disabled={busy || !canTrade}
          className="rounded-md bg-emerald-400 px-4 py-2 font-semibold text-slate-950 disabled:opacity-50">
          Enviar ordem
        </button>
      </form>
      {error && <p role="alert" className="mt-4 text-rose-300">{error}</p>}
      {latest && <p role="status" className="mt-4 text-emerald-300">{latest}</p>}
      <div className="mt-6 flex items-center justify-between gap-4">
        <h3 className="font-medium">Ordens</h3>
        <button type="button" disabled={busy} onClick={refresh} className="text-sm text-emerald-300 underline">
          Atualizar ordens
        </button>
      </div>
      {orders.length ? (
        <ul className="mt-3 divide-y divide-slate-800">
          {orders.map((order) => (
            <li key={order.id} className="flex justify-between gap-3 py-3 text-sm">
              <span>{order.symbol} · {order.quantity.toLocaleString('pt-BR', { maximumFractionDigits: 6 })}</span>
              <span>{usd.format(order.reservedUsd)} · {orderStatusLabels[order.status]}</span>
              <button type="button" className="text-emerald-300 underline" onClick={() => setAuditId(order.id)}
                aria-label={`Histórico de ${order.symbol}, ordem ${order.id}`}>Histórico</button>
            </li>
          ))}
        </ul>
      ) : <p className="mt-3 text-sm text-slate-300">Nenhuma ordem registrada.</p>}
      {auditedOrder && (
        <OrderAuditDialog key={auditedOrder.id} orderId={auditedOrder.id} orderStatus={auditedOrder.status}
          headers={headers} onClose={() => setAuditId(undefined)} />
      )}
    </section>
  )
}
