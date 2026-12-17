import { ArrowLeft } from 'lucide-react'
import { authorName } from './SiteLayout'

const profileLinks = [
  { name: 'GitHub', href: 'https://github.com/Weiderson' },
  { name: 'LinkedIn', href: 'https://www.linkedin.com/in/weiderson/' },
]

export function AboutPage() {
  return (
    <div className="space-y-8">
      <div>
        <a href="/" className="inline-flex items-center gap-2 rounded text-sm font-medium text-emerald-300 underline-offset-4 hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-emerald-300">
          <ArrowLeft aria-hidden="true" className="h-4 w-4" />
          Voltar ao painel
        </a>
        <h1 className="mt-5 text-3xl font-semibold tracking-tight sm:text-4xl">Sobre o GlobalTrade-OMS</h1>
        <p className="mt-3 max-w-2xl leading-relaxed text-slate-300">
          Projeto de portfólio que demonstra câmbio de reais para dólares e compra fracionada de ativos
          em uma conta simulada. O painel atualiza as cotações e o andamento das ordens automaticamente.
        </p>
      </div>

      <section aria-labelledby="order-flow" className="rounded-xl border border-slate-800 bg-slate-900 p-5 sm:p-6">
        <h2 id="order-flow" className="text-xl font-semibold">Como uma ordem é processada</h2>
        <ol className="mt-4 list-decimal space-y-3 pl-5 leading-relaxed text-slate-300 marker:font-semibold marker:text-emerald-300">
          <li>A API .NET reserva o saldo em dólares e grava a ordem no MySQL.</li>
          <li>O RabbitMQ entrega a mensagem ao Worker, que processa a ordem em segundo plano.</li>
          <li>O SignalR atualiza o painel React, e o MongoDB guarda o histórico para consulta.</li>
        </ol>
      </section>

      <section aria-labelledby="market-data-title" className="rounded-xl border border-slate-800 bg-slate-900 p-5 sm:p-6">
        <h2 id="market-data-title" className="text-xl font-semibold">Cotações de mercado</h2>
        <p className="mt-3 leading-relaxed text-slate-300">
          O GlobalTrade usa cotações simuladas por padrão. Quando a integração com a Finnhub está ativada,
          o sistema consulta preços de mercado pela internet. Se a consulta falhar, o sistema volta a usar
          o simulador. O painel indica a origem do preço exibido.
        </p>
      </section>

      <section aria-labelledby="demo-guide-title" className="rounded-xl border border-slate-800 bg-slate-900 p-5 sm:p-6">
        <h2 id="demo-guide-title" className="text-xl font-semibold">O que testar na demonstração</h2>
        <ul className="mt-4 list-disc space-y-3 pl-5 leading-relaxed text-slate-300 marker:text-emerald-300">
          <li>Converta reais em dólares e confira os saldos atualizados no painel.</li>
          <li>Envie uma ordem de compra fracionada e acompanhe a reserva em dólares e o status da execução.</li>
          <li>Abra a auditoria da ordem para ver os horários e as etapas registradas durante o processamento.</li>
        </ul>
      </section>

      <section aria-labelledby="author-title" className="rounded-xl border border-slate-800 bg-slate-900 p-5 sm:p-6">
        <h2 id="author-title" className="text-xl font-semibold">Sobre o autor</h2>
        <div className="mt-5 flex flex-col gap-5 sm:flex-row sm:items-start">
          <img src="/weiderson-perfil.webp" width="96" height="96" alt=""
            className="h-24 w-24 shrink-0 rounded-full object-cover ring-2 ring-slate-700" />
          <div>
            <h3 className="text-lg font-semibold">{authorName}</h3>
            <p className="mt-1 font-medium text-emerald-300">Analista Desenvolvedor Full Stack .NET</p>
            <p className="mt-2 leading-relaxed text-slate-300">
              Desenvolvo aplicações web, APIs e integrações, com experiência em projetos para a indústria,
              o setor de energia e o setor público.
            </p>
            <ul className="mt-4 flex flex-wrap gap-x-5 gap-y-2" aria-label="Perfis profissionais">
              {profileLinks.map(({ name, href }) => (
                <li key={name}>
                  <a href={href} target="_blank" rel="noopener noreferrer"
                    className="inline-block rounded font-medium text-emerald-300 underline underline-offset-4 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-emerald-300">
                    {name}
                    <span className="sr-only"> (abre em nova aba)</span>
                  </a>
                </li>
              ))}
            </ul>
          </div>
        </div>
      </section>
    </div>
  )
}
