import { orderStatusLabels, type OrderStatus } from './OrderAuditDialog'

const statusStyles: Record<OrderStatus, string> = {
  Pending: 'bg-amber-950 text-amber-200',
  Executed: 'bg-emerald-950 text-emerald-200',
  Rejected: 'bg-rose-950 text-rose-200',
}

const statusDetails: Record<OrderStatus, string> = {
  Pending: 'Dólares reservados. Aguardando execução.',
  Executed: 'Compra concluída.',
  Rejected: 'O valor reservado voltou ao saldo disponível.',
}

export function OrderProgress({ order }: { order?: { symbol: string; status: OrderStatus } }) {
  return (
    <div role="status" aria-atomic="true">
      {order && (
        <div className="mt-4 rounded-md border border-slate-700 bg-slate-950 p-3">
          <div className="flex flex-wrap items-center gap-x-3 gap-y-2 text-sm">
            <span className="font-medium">Última ordem de {order.symbol}</span>
            <span className={`rounded-full px-2 py-1 font-medium ${statusStyles[order.status]}`}>
              {orderStatusLabels[order.status]}
            </span>
          </div>
          <p className="mt-1 text-sm text-slate-300">{statusDetails[order.status]}</p>
        </div>
      )}
    </div>
  )
}
