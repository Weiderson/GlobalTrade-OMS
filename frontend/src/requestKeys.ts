const pendingKeys = new Map<string, string>()

export function getRequestKey(path: string, body: string) {
  const entry = `globaltrade:${path}:${body}`
  let key = pendingKeys.get(entry)
  try {
    key ??= sessionStorage.getItem(entry) ?? undefined
  } catch {
    // A chave desta tentativa ainda pode ser mantida na memória da página.
  }
  key ??= crypto.randomUUID()
  pendingKeys.set(entry, key)
  try {
    sessionStorage.setItem(entry, key)
  } catch {
    // O armazenamento da sessão pode estar desativado.
  }
  return key
}

export function clearRequestKey(path: string, body: string) {
  const entry = `globaltrade:${path}:${body}`
  pendingKeys.delete(entry)
  try {
    sessionStorage.removeItem(entry)
  } catch {
    // O armazenamento da sessão pode estar desativado.
  }
}
