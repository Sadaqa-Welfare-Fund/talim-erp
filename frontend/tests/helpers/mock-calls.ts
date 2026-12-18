/**
 * Typed access to a spy's recorded call arguments.
 *
 * `spy.mock.calls[0][1]` is unsafe under `noUncheckedIndexedAccess`: indexing a
 * possibly-empty array yields `T | undefined`, so every assertion that reaches
 * into a call argument fails typecheck. Asserting the call happened — and saying
 * so in the failure message — is better than silencing it with `!`, which would
 * report "cannot read property of undefined" instead of "the spy was never
 * called".
 */

interface SpyLike<A extends unknown[]> {
  mock: { calls: A[] }
}

/** The arguments of the spy's Nth call (default: first). Throws if absent. */
export function callArgs<A extends unknown[]>(spy: SpyLike<A>, index = 0): A {
  const call = spy.mock.calls[index]
  if (!call) {
    throw new Error(
      `expected the spy to have been called at least ${index + 1} time(s), but it has ${spy.mock.calls.length} call(s)`,
    )
  }
  return call
}

/** A single argument of the spy's Nth call. Throws if the call is absent. */
export function callArg<A extends unknown[]>(spy: SpyLike<A>, argIndex: number, callIndex = 0) {
  return callArgs(spy, callIndex)[argIndex]
}
