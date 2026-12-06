import { useEffect, useRef, useState } from 'react'

export type OrderStatus = 'Pending' | 'Executed' | 'Rejected'
export const orderStatusLabels = { Pending: 'Pendente', Executed: 'Executada', Rejected: 'Rejeitada' }

type AuditEntry = {
  messageId: string
  status: OrderStatus
  occurredAt: string
  reason: string | null
}

type Props = {
  orderId: string
  orderStatus: OrderStatus
  headers: Record<string, string>
  onClose: () => void
}

const timestamp = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'medium' })

export function OrderAuditDialog({ orderId, orderStatus, headers, onClose }: Props) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [entries, setEntries] = useState<AuditEntry[]>()
  const [error, setError] = useState(false)
  const [reload, setReload] = useState(0)

  useEffect(() => {
    dialog.current?.showModal()
  }, [])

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
    <dialog ref={dialog} onClose={onClose} aria-labelledby="audit-title"
      className="m-auto w-[min(92vw,28rem)] rounded-xl border border-slate-700 bg-slate-900 p-5 text-slate-100 backdrop:bg-slate-950/75">
      <div className="flex items-center justify-between gap-3">
        <h3 id="audit-title" className="text-lg font-medium">Histórico da ordem</h3>
        <form method="dialog">
          <button className="text-sm text-emerald-300 underline">Fechar</button>
        </form>
      </div>
      {error ? (
        <p role="alert" className="mt-4 text-sm text-rose-300">A auditoria está temporariamente indisponível.</p>
      ) : entries === undefined ? (
        <p role="status" className="mt-4 text-sm text-slate-300">Carregando histórico…</p>
      ) : entries.length === 0 ? (
        <p className="mt-4 text-sm text-slate-300">Aguardando o primeiro registro de auditoria.</p>
      ) : (
        <ol className="mt-4 space-y-3">
          {entries.map((entry) => (
            <li key={entry.messageId} className="border-l-2 border-emerald-700 pl-3 text-sm">
              <p className="font-medium">{orderStatusLabels[entry.status]}</p>
              <time dateTime={entry.occurredAt} className="text-slate-300">{timestamp.format(new Date(entry.occurredAt))}</time>
              {entry.reason && <p className="text-slate-300">{entry.reason}</p>}
            </li>
          ))}
        </ol>
      )}
      <button onClick={() => setReload((current) => current + 1)} className="mt-5 text-sm text-emerald-300 underline">
        Atualizar histórico
      </button>
    </dialog>
  )
}
