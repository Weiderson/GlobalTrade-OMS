import { HubConnectionBuilder } from '@microsoft/signalr'
import { useEffect, useEffectEvent, useState } from 'react'

export type MarketQuote = {
  symbol: string
  priceUsd: number
  quotedAt: string
  isSimulated: boolean
}

type OrderUpdate = { orderId: string }

export function useMarketUpdates(
  onQuote: (quote: MarketQuote) => void,
  onOrder: (update: OrderUpdate) => void,
  onConnected: () => void,
) {
  const [connected, setConnected] = useState(false)
  const receiveQuote = useEffectEvent(onQuote)
  const receiveOrder = useEffectEvent(onOrder)
  const refresh = useEffectEvent(onConnected)

  useEffect(() => {
    let stopped = false
    let retry: ReturnType<typeof setTimeout> | undefined
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/market?demoAccount=demo')
      .withAutomaticReconnect()
      .build()

    async function connect() {
      try {
        await connection.start()
        if (!stopped) {
          setConnected(true)
          refresh()
        }
      } catch {
        if (!stopped) retry = setTimeout(() => void connect(), 3000)
      }
    }

    connection.on('MarketQuoteUpdated', (quote: MarketQuote) => {
      if (!stopped) receiveQuote(quote)
    })
    connection.on('OrderStatusChanged', (update: OrderUpdate) => {
      if (!stopped) receiveOrder(update)
    })
    connection.onreconnecting(() => {
      if (!stopped) setConnected(false)
    })
    connection.onreconnected(() => {
      if (!stopped) {
        setConnected(true)
        refresh()
      }
    })
    connection.onclose(() => {
      if (!stopped) {
        setConnected(false)
        retry = setTimeout(() => void connect(), 3000)
      }
    })

    void connect()
    return () => {
      stopped = true
      clearTimeout(retry)
      void connection.stop().catch(() => undefined)
    }
  }, [])

  return connected
}
