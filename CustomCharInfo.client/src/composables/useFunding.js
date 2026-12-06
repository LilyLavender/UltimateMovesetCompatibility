import { ref } from 'vue'
import api from '@/services/api'

const funding = ref(null)
const loaded = ref(false)
let request = null

const load = () =>
  api
    .get('/funding')
    .then((res) => {
      funding.value = res.data?.enabled ? res.data : null
    })
    .catch(() => {
      funding.value = null
    })
    .finally(() => {
      loaded.value = true
    })

export function useFunding() {
  request ??= load()
  const refresh = () => (request = load())
  return { funding, loaded, refresh }
}
