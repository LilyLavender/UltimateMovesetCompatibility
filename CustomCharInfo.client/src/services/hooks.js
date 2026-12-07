import { HookMethod, HOOK_METHOD_NAMES } from '@/globals'
import { formatOffset } from '@/services/offsets'

export const isSmashlineMethod = (method) =>
  method === HookMethod.SmashlineKind || method === HookMethod.SmashlineCostume

export const vtableName = (vtable) => (vtable?.slotName ? `${vtable.kind} ${vtable.slotName}` : '')

export const hookName = (hook, method = HookMethod.OffsetPatch) => {
  const byVtable = vtableName(hook?.vtable ?? hook)
  if (isSmashlineMethod(method) && byVtable) return byVtable
  return hook?.offset ? formatOffset(hook.offset) : byVtable
}

export const hookTitle = (hook) => `${hookName(hook)} (${hook.description})`

export const hookMethods = (hook) => [
  ...(hook?.offset ? [HookMethod.OffsetPatch] : []),
  ...(hook?.vtable ? [HookMethod.SmashlineKind, HookMethod.SmashlineCostume] : []),
]

export const hookMethodOptions = (hook) =>
  hookMethods(hook).map((value) => ({ title: HOOK_METHOD_NAMES[value], value }))

export const defaultHookMethod = (hook) => hookMethods(hook)[0] ?? HookMethod.OffsetPatch

export const compareHooks = (a, b) => {
  if (a.offset && b.offset) return parseInt(a.offset, 16) - parseInt(b.offset, 16)
  if (a.offset || b.offset) return a.offset ? -1 : 1
  return hookName(a).localeCompare(hookName(b))
}
