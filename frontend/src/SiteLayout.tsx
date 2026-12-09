import { Activity } from 'lucide-react'
import type { ReactNode } from 'react'

export const authorName = 'Weiderson Mendes Queiroz'

type SiteLayoutProps = {
  children: ReactNode
  isAboutPage: boolean
}

export function SiteLayout({ children, isAboutPage }: SiteLayoutProps) {
  return (
    <div className="flex min-h-screen flex-col bg-slate-950 text-slate-100">
      <header className="border-b border-slate-800">
        <div className="mx-auto max-w-3xl px-5 py-5">
          <a href="/" className="inline-flex items-center gap-3 rounded font-semibold focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-emerald-300">
            <Activity aria-hidden="true" className="h-5 w-5 text-emerald-400" />
            GlobalTrade-OMS
          </a>
        </div>
      </header>
      <main className="mx-auto w-full max-w-3xl flex-1 px-5 py-10">
        {children}
      </main>
      <footer className="border-t border-slate-800">
        <div className="mx-auto flex max-w-3xl flex-wrap items-center justify-between gap-x-5 gap-y-2 px-5 py-5 text-sm">
          <p className="text-slate-300">Desenvolvido por {authorName}</p>
          <a href="/sobre" aria-current={isAboutPage ? 'page' : undefined}
            className="rounded font-medium text-emerald-300 underline-offset-4 hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-emerald-300">
            Sobre o projeto
          </a>
        </div>
      </footer>
    </div>
  )
}
