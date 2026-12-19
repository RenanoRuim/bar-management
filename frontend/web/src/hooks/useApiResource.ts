import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type Dispatch,
  type SetStateAction,
} from 'react'

export function errorMessage(cause: unknown, fallback: string): string {
  return cause instanceof Error && cause.message ? cause.message : fallback
}

export interface ApiResource<T> {
  data: T
  loading: boolean
  error: string
  reload: () => Promise<void>
  setData: Dispatch<SetStateAction<T>>
}

/**
 * Carrega um recurso da API mantendo estado de carregamento, erro e recarga.
 *
 * `load` precisa ser estável (por exemplo, `useCallback`), pois a identidade
 * dele define quando o recurso é buscado de novo. Respostas antigas são
 * descartadas, evitando que uma requisição lenta sobrescreva a mais recente.
 */
export function useApiResource<T>(
  load: () => Promise<T>,
  initialValue: T,
): ApiResource<T> {
  const [data, setData] = useState<T>(initialValue)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const requestId = useRef(0)

  const reload = useCallback(async () => {
    const current = ++requestId.current
    setLoading(true)
    setError('')
    try {
      const result = await load()
      if (current === requestId.current) setData(result)
    } catch (cause) {
      if (current === requestId.current) {
        setError(errorMessage(cause, 'Não foi possível carregar os dados.'))
      }
    } finally {
      if (current === requestId.current) setLoading(false)
    }
  }, [load])

  useEffect(() => {
    void reload()
    return () => {
      requestId.current += 1
    }
  }, [reload])

  return { data, loading, error, reload, setData }
}
