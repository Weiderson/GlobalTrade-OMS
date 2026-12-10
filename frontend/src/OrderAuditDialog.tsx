import { useEffect, useRef, useState } from 'react'

export type OrderStatus = 'Pending' | 'Executed' | 'Rejected'
export const orderStatusLabels = { Pending: 'Pendente', Executed: 'Executada', Rejected: 'Rejeitada' }

type AuditEntry = {
  messageId: string
  status: OrderStatus
  occurredAt: string
  reason: string | null
  origin?: 'WebPanel'
}

type AuditProps = {
  orderId: string
  orderStatus: OrderStatus
  headers: Record<string, string>
}

const timestamp = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'medium' })
const acceptedOrderPath = ['API', 'MySQL (ordem e outbox)']
const finishedOrderPath = [...acceptedOrderPath, 'RabbitMQ', 'Worker', 'MySQL (resultado)']
const auditActions: Record<OrderStatus, string> = {
  Pending: 'Ordem aceita e dólares reservados.',
  Executed: 'Compra concluída e posição atualizada.',
  Rejected: 'Ordem rejeitada e dólares devolvidos ao saldo disponível.',
}

export function OrderAuditTimeline({ entries }: { entries: AuditEntry[] }) {
  if (entries.length === 0) {
    return <p role="status" className="mt-4 text-sm text-slate-300">Aguardando o primeiro registro de auditoria.</p>
  }

  return (
    <>
      <ol className="mt-4 space-y-4">
        {entries.map((entry) => (
          <li key={entry.messageId} className="border-l-2 border-emerald-700 pl-3 text-sm">
            <p className="font-medium">{orderStatusLabels[entry.status]}</p>
            <p className="text-slate-300">
              <time dateTime={entry.occurredAt}>{timestamp.format(new Date(entry.occurredAt))}</time>
              {' · '}{auditActions[entry.status]}
            </p>
            {entry.reason && <p className="text-slate-300">{entry.reason}</p>}
            <ol aria-label="Caminho percorrido pela ordem" className="mt-2 flex flex-wrap gap-1.5 text-xs text-slate-200">
              {[
                ...(entry.origin === 'WebPanel' ? ['Painel (React)'] : []),
                ...(entry.status === 'Pending' ? acceptedOrderPath : finishedOrderPath),
              ].map((step, index) => (
                <li key={step} className="inline-flex items-center gap-1.5">
                  {index > 0 && <span aria-hidden="true" className="text-slate-400">→</span>}
                  <span className="rounded-md bg-slate-800 px-2 py-1">{step}</span>
                </li>
              ))}
            </ol>
          </li>
        ))}
      </ol>
      <p className="mt-3 text-xs text-slate-300">Auditoria armazenada no MongoDB.</p>
    </>
  )
}

export function OrderAuditHistory({ orderId, orderStatus, headers }: AuditProps) {
  const [entries, setEntries] = useState<AuditEntry[]>()
  const [error, setError] = useState(false)
  const [reload, setReload] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    let retry: ReturnType<typeof setTimeout> | undefined
    async function load(remaining: number) {
      try {
        const response = await fetch(`/api/orders/${orderId}/audit`, { headers, signal: controller.signal })
        if (!response.ok) throw new Error()
        const upcoming: AuditEntry[] = await response.json()
        if (controller.signal.aborted) return
        setEntries(upcoming)
        setError(false)
        if (remaining > 0 && !upcoming.some((entry) => entry.status === orderStatus)) {
          retry = setTimeout(() => void load(remaining - 1), 1000)
        }
      } catch {
        if (!controller.signal.aborted) setError(true)
      }
    }

    void load(3)
    return () => {
      controller.abort()
      clearTimeout(retry)
    }
  }, [orderId, orderStatus, headers, reload])

  return (
    <>
      {error ? (
        <p role="alert" className="mt-4 text-sm text-rose-300">A auditoria está temporariamente indisponível.</p>
      ) : entries === undefined ? (
        <p role="status" className="mt-4 text-sm text-slate-300">Carregando histórico…</p>
      ) : (
        <OrderAuditTimeline entries={entries} />
      )}
      <button type="button" onClick={() => setReload((current) => current + 1)} className="mt-5 text-sm text-emerald-300 underline">
        Atualizar histórico
      </button>
    </>
  )
}

export function OrderAuditDialog({ onClose, ...audit }: AuditProps & { onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)

  useEffect(() => {
    dialog.current?.showModal()
  }, [])

  return (
    <dialog ref={dialog} onClose={onClose} aria-labelledby="audit-title"
      className="m-auto w-[min(92vw,28rem)] rounded-xl border border-slate-700 bg-slate-900 p-5 text-slate-100 backdrop:bg-slate-950/75">
      <div className="flex items-center justify-between gap-3">
        <h3 id="audit-title" className="text-lg font-medium">Histórico da ordem</h3>
        <form method="dialog">
          <button className="text-sm text-emerald-300 underline">Fechar</button>
        </form>
      </div>
      <OrderAuditHistory {...audit} />
    </dialog>
  )
}
