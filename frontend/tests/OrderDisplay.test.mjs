import assert from 'node:assert/strict'
import { after, before, test } from 'node:test'
import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { createServer } from 'vite'

let server
let OrderProgress
let OrderAuditTimeline
let OrderPanel
let OrderListHeader

before(async () => {
  server = await createServer({
    appType: 'custom',
    optimizeDeps: { noDiscovery: true, include: [] },
    server: { middlewareMode: true, watch: null, hmr: false },
  })
  const [progress, audit, panel] = await Promise.all([
    server.ssrLoadModule('/src/OrderProgress.tsx'),
    server.ssrLoadModule('/src/OrderAuditDialog.tsx'),
    server.ssrLoadModule('/src/OrderPanel.tsx'),
  ])
  OrderProgress = progress.OrderProgress
  OrderAuditTimeline = audit.OrderAuditTimeline
  OrderPanel = panel.OrderPanel
  OrderListHeader = panel.OrderListHeader
})

after(async () => server?.close())

test('mantém o aviso de status vazio até o envio da primeira ordem', () => {
  const html = renderToStaticMarkup(createElement(OrderProgress))
  assert.match(html, /role="status" aria-atomic="true"/)
  assert.doesNotMatch(html, /Última ordem/)
})

for (const [status, label, detail] of [
  ['Pending', 'Pendente', 'Dólares reservados. Aguardando execução.'],
  ['Executed', 'Executada', 'Compra concluída.'],
  ['Rejected', 'Rejeitada', 'O valor reservado voltou ao saldo disponível.'],
]) {
  test(`mostra o ativo e o status ${label} da última ordem`, () => {
    const html = renderToStaticMarkup(createElement(OrderProgress, { order: { symbol: 'AAPL', status } }))
    assert.match(html, /Última ordem de AAPL/)
    assert.ok(html.includes(`>${label}<`))
    assert.ok(html.includes(detail))
  })
}

test('exibe a seção de auditoria abaixo da lista mesmo sem ordens', () => {
  const html = renderToStaticMarkup(createElement(OrderPanel, {
    headers: { 'X-Demo-Account': 'demo' }, canTrade: true, onChanged: async () => {},
  }))
  const orders = html.indexOf('Nenhuma ordem registrada.')
  assert.ok(orders >= 0)
  assert.ok(html.indexOf('Auditoria da última ordem') > orders)
  assert.match(html, /Nenhuma ordem registrada para exibir a auditoria\./)
})

for (const [name, connected, ordersUnavailable, shouldShow] of [
  ['com conexão ativa e consulta bem-sucedida', true, false, false],
  ['sem conexão em tempo real', false, false, true],
  ['com falha na consulta de ordens', true, true, true],
]) {
  test(`controla a atualização manual ${name}`, () => {
    const html = renderToStaticMarkup(createElement(OrderListHeader, {
      connected, ordersUnavailable, busy: false, onRefresh: () => {},
    }))
    assert.equal(html.includes('Atualizar ordens'), shouldShow)
  })
}

test('aguarda registros quando a auditoria da ordem ainda está vazia', () => {
  const html = renderToStaticMarkup(createElement(OrderAuditTimeline, { entries: [] }))
  assert.match(html, /Aguardando o primeiro registro de auditoria/)
  assert.doesNotMatch(html, /<time/)
})

test('mostra os registros de auditoria na ordem recebida com horários e motivo', () => {
  const firstTime = '2026-12-10T12:00:00Z'
  const secondTime = '2026-12-10T12:00:02Z'
  const html = renderToStaticMarkup(createElement(OrderAuditTimeline, { entries: [
    { messageId: '1', status: 'Pending', occurredAt: firstTime, reason: null },
    { messageId: '2', status: 'Rejected', occurredAt: secondTime, reason: 'Limite da posição excedido.' },
  ] }))
  const pending = html.indexOf('Pendente')
  assert.ok(pending >= 0)
  assert.ok(html.indexOf('Rejeitada') > pending)
  assert.ok(html.includes(`dateTime="${firstTime}"`))
  assert.ok(html.includes(`dateTime="${secondTime}"`))
  assert.match(html, /Limite da posição excedido\./)
})

test('mostra somente API e MySQL no caminho da ordem pendente', () => {
  const html = renderToStaticMarkup(createElement(OrderAuditTimeline, { entries: [
    { messageId: '1', status: 'Pending', occurredAt: '2026-12-10T12:00:00Z', reason: null },
  ] }))
  const timeEnd = html.indexOf('</time>')
  assert.ok(timeEnd >= 0)
  assert.ok(html.indexOf('Ordem aceita e dólares reservados.') > timeEnd)
  assert.match(html, /aria-label="Caminho percorrido pela ordem"/)
  assert.match(html, />API<.*>MySQL \(ordem e outbox\)</)
  assert.doesNotMatch(html, /Painel \(React\)|RabbitMQ|Worker|MySQL \(resultado\)/)
})

for (const status of ['Pending', 'Executed', 'Rejected']) {
  test(`inclui o Painel antes da API quando a origem está registrada em ${status}`, () => {
    const html = renderToStaticMarkup(createElement(OrderAuditTimeline, { entries: [
      { messageId: '1', status, occurredAt: '2026-12-10T12:00:00Z', reason: null, origin: 'WebPanel' },
    ] }))
    assert.match(html, />Painel \(React\)<.*>API<.*>MySQL \(ordem e outbox\)</)
  })
}

for (const [status, action] of [
  ['Executed', 'Compra concluída e posição atualizada.'],
  ['Rejected', 'Ordem rejeitada e dólares devolvidos ao saldo disponível.'],
]) {
  test(`mostra o caminho até o resultado da ordem ${status}`, () => {
    const html = renderToStaticMarkup(createElement(OrderAuditTimeline, { entries: [
      { messageId: '1', status, occurredAt: '2026-12-10T12:00:02Z', reason: null },
    ] }))
    assert.ok(html.includes(action))
    assert.match(html, />API<.*>MySQL \(ordem e outbox\)<.*>RabbitMQ<.*>Worker<.*>MySQL \(resultado\)</)
    assert.match(html, /Auditoria armazenada no MongoDB\./)
    assert.equal((html.match(/<time /g) ?? []).length, 1)
  })
}
