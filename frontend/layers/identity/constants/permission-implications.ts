/**
 * The implications a permission set has to satisfy, and the closure that makes
 * one satisfy them.
 *
 * WHY THIS EXISTS. The backend resolves permissions as a FLAT SET with no
 * hierarchy: `srm:partners.manage` grants nothing that `srm:partners.read`
 * grants. A role holding one without the other is not stricter, it is broken,
 * and it breaks in the least legible way available. `useSrmAccess.canRead` is
 * `canManage(x) || hasRead(x)`, so the CLIENT does apply the hierarchy: the nav
 * offers the module, the route admits the caller, and the first request is
 * refused. The person is ejected from a screen the application just sent them
 * to, with nothing on it naming a missing permission.
 *
 * TWO EDGES.
 *
 *     within a row      manage    →  read      they rise and fall together
 *     within a module   anything  →  the gate  a permission needs its door
 *
 * The second is deliberately NOT written as "any `srm:*` implies `srm.access`".
 * The editor derives its entire structure from the key grammar and says so at
 * the top of its file — "no `srm:` hardcoding" — so the rule is expressed as
 * "a permission of a module that HAS a gate implies that gate". `authz`
 * publishes no `.access` key, so it falls out untouched without being excluded,
 * and a second gated module would be covered on arrival.
 *
 * PURE, and that is what makes it useful twice. The editor calls it to keep the
 * checkboxes legal; `onSave` calls it again on the set being sent, without
 * trusting the controls that produced it. If the two ever drift, the payload
 * still cannot carry an illegal set.
 */

/** `<module>[:<resource>].<action>` — the shape every permission key takes. */
const PERM_RE = /^([a-z]+)(?::([a-z]+))?\.([a-z]+)$/

/** The action a module's gate is spelled with. */
const GATE_ACTION = 'access'

/** The action that every other action in the same row depends on. */
const IMPLIED_ACTION = 'read'

/** The action that implies `read`. Not `create`/`update`/`delete` — see below. */
const IMPLYING_ACTION = 'manage'

interface ParsedKey {
  module: string
  resource?: string
  action: string
}

function parse(key: string): ParsedKey | null {
  const m = PERM_RE.exec(key)
  if (!m) return null
  const [, module, resource, action] = m
  return { module: module!, resource, action: action! }
}

/** The key of the same module and resource, with a different action. */
function sibling(p: ParsedKey, action: string): string {
  return p.resource ? `${p.module}:${p.resource}.${action}` : `${p.module}.${action}`
}

/** A module's gate key, whether or not the catalogue publishes it. */
function gateOf(module: string): string {
  return `${module}.${GATE_ACTION}`
}

/**
 * Closes a permission set under both implications.
 *
 * ONLY ADDS KEYS THE CATALOGUE CONTAINS. A derived key that does not exist
 * would be sent to an endpoint that rejects the whole payload, so the closure
 * checks before it adds rather than trusting the grammar to be complete.
 *
 * IDEMPOTENT. Closing an already-closed set returns the same members, which is
 * what lets the load path compare the two and decide whether a stored role was
 * illegal.
 *
 * NOT EXTENDED TO `create` / `update` / `delete`. The editor's `ACTION_ORDER`
 * anticipates those columns and the catalogue contains none of them; whether
 * they imply `read` is plausible and unverified, and guessing at a contract
 * nobody has read is how a rule like this stops being trustworthy.
 */
export function closePermissions(selected: readonly string[], catalog: readonly string[]): string[] {
  const available = new Set(catalog)
  const out = new Set(selected.filter((k) => available.has(k)))

  for (const key of [...out]) {
    const p = parse(key)
    if (!p) continue

    // Edge one, and it skips the gate: `<module>.access` is not a row, so it
    // has no `read` sibling to imply.
    if (p.action === IMPLYING_ACTION) {
      const read = sibling(p, IMPLIED_ACTION)
      if (available.has(read)) out.add(read)
    }

    // Edge two. A module with no gate in the catalogue adds nothing.
    if (p.action !== GATE_ACTION) {
      const gate = gateOf(p.module)
      if (available.has(gate)) out.add(gate)
    }
  }

  return [...out]
}

/**
 * What removing `key` must take with it, so each implication holds in reverse.
 *
 * The same rule read backwards. "This role must not read partners" cannot
 * coexist with "it may manage them", and "this role has no access to the
 * module" cannot coexist with holding a permission inside it. Leaving the
 * dependent behind produces exactly the illegal state the forward rule exists
 * to prevent.
 */
export function dependentsOf(key: string, catalog: readonly string[]): string[] {
  const p = parse(key)
  if (!p) return []

  // Removing a module's gate removes the module.
  if (p.action === GATE_ACTION && !p.resource) {
    return catalog.filter((k) => {
      const q = parse(k)
      return !!q && q.module === p.module && k !== key
    })
  }

  // Removing `read` removes the `manage` that depended on it.
  if (p.action === IMPLIED_ACTION) {
    const manage = sibling(p, IMPLYING_ACTION)
    return catalog.includes(manage) ? [manage] : []
  }

  return []
}

/**
 * The keys a set is missing to be legal. Empty when it already is.
 *
 * Used by the editor to say WHAT it corrected when a stored role turns out to
 * violate the rules, because a page that opens with unsaved changes and no
 * explanation is indistinguishable from a defect.
 */
export function missingImplications(
  selected: readonly string[],
  catalog: readonly string[],
): string[] {
  const held = new Set(selected)
  return closePermissions(selected, catalog).filter((k) => !held.has(k))
}
