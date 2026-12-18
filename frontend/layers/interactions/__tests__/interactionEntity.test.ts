import { describe, expect, it } from 'vitest'
import { activityMarker } from '~~/layers/shared/constants/activity-markers'
import { entity, entityIcon } from '~~/layers/shared/theme/tokens'
import {
  INTERACTION_ENTITY_LABEL,
  INTERACTION_ENTITY_META,
  interactionEntityMeta,
} from '~~/layers/interactions/constants/interaction-entity'
import { INTERACTION_ENTITY_TYPES } from '~~/layers/interactions/types/interaction'

/**
 * The feed's entity table, tested as data.
 *
 * The rendering is a handful of class bindings; what is worth protecting is the
 * table behind them — that every type the API can send has a colour, a label and
 * a permission, and that the colours are the app's module palette rather than a
 * second set invented here.
 */
describe('interaction entity table', () => {
  it('covers every entity type the API can send', () => {
    for (const type of INTERACTION_ENTITY_TYPES) {
      expect(INTERACTION_ENTITY_META[type]).toBeDefined()
      expect(INTERACTION_ENTITY_LABEL[type]).toBeTruthy()
    }
  })

  /**
   * The whole point of the marker decision: the hue reports the module, and it is
   * the SAME hue that module wears everywhere else. A palette invented here would
   * make a partner blue on this page and something else on the partner page.
   */
  it('takes its colours from the shared module palette', () => {
    expect(INTERACTION_ENTITY_META.Partners.colour).toBe(entity.partner)
    expect(INTERACTION_ENTITY_META.Contacts.colour).toBe(entity.contact)
    expect(INTERACTION_ENTITY_META.Campaigns.colour).toBe(entity.campaign)
    expect(INTERACTION_ENTITY_META.Projects.colour).toBe(entity.project)
    expect(INTERACTION_ENTITY_META.Tasks.colour).toBe(entity.task)
  })

  /** The module word above the subject is written in its hue, the same ink the detail cards use. */
  it('writes the module name in the shared module ink', () => {
    expect(INTERACTION_ENTITY_META.Partners.ink).toBe(entityIcon.partner)
    expect(INTERACTION_ENTITY_META.Tasks.ink).toBe(entityIcon.task)
  })

  /** Two modules must never be indistinguishable — that is the axis this page scans on. */
  it('gives every type a distinct colour', () => {
    const colours = INTERACTION_ENTITY_TYPES.map((t) => INTERACTION_ENTITY_META[t].colour)

    expect(new Set(colours).size).toBe(colours.length)
  })

  it('names each type in the singular, for reading beside one record', () => {
    expect(INTERACTION_ENTITY_LABEL.Partners).toBe('Partner')
    expect(INTERACTION_ENTITY_LABEL.Tasks).toBe('Task')
  })

  /**
   * `srm:interactions.read` grants no resource, so the link is gated on the
   * record's own module. A type whose `resource` were wrong would offer a link
   * the reader cannot follow, or hide one they could.
   */
  it('points each type at the permission that opens its records', () => {
    expect(INTERACTION_ENTITY_META.Partners.resource).toBe('partners')
    expect(INTERACTION_ENTITY_META.Contacts.resource).toBe('contacts')
    expect(INTERACTION_ENTITY_META.Campaigns.resource).toBe('campaigns')
    expect(INTERACTION_ENTITY_META.Projects.resource).toBe('projects')
    expect(INTERACTION_ENTITY_META.Tasks.resource).toBe('tasks')
  })

  it('builds the record route for the five modules that have detail pages', () => {
    expect(INTERACTION_ENTITY_META.Partners.route?.('abc')).toBe('/partners/abc')
    expect(INTERACTION_ENTITY_META.Tasks.route?.('abc')).toBe('/tasks/abc')
  })

  /**
   * Notes and Documents are in the API's vocabulary and have no detail page.
   * A route invented for them would produce a link to a 404.
   */
  it('offers no route for the modules with no detail page', () => {
    expect(INTERACTION_ENTITY_META.Notes.route).toBeNull()
    expect(INTERACTION_ENTITY_META.Documents.route).toBeNull()
  })
})

/**
 * The glyph half of the marker. The tone the same table carries is used by the
 * five per-record panels and deliberately ignored by this feed, so these assert
 * the icon alone.
 */
describe('marker glyphs on the feed', () => {
  it('gives the actions this feed actually carries a glyph of their own', () => {
    // The seven the dev environment reported on the first real call, plus the
    // edits that dominate the stream. A run of identical neutral dots is most of
    // the screen otherwise.
    const seen = [
      'Activated', 'Approved', 'Created', 'LinkedToPartner',
      'ManagerAssigned', 'ProfileUpdated', 'Updated',
    ]

    for (const action of seen) {
      expect(activityMarker(action).icon).not.toBe(activityMarker('NeverEmitted').icon)
    }
  })

  it('falls back to a neutral glyph for an action it has never seen', () => {
    expect(activityMarker('SomethingTheBackendHasNotInvented').icon).toMatch(/^i-(lucide|tabler)-/)
  })

  /**
   * The entity type gets the same treatment the action already had, and it needs
   * it more. `entityType` is typed as a closed union built from this table, so
   * the compiler proves every lookup total, while the value arrives as JSON that
   * nothing validates. The day an eighth `SrmModule` ships with an activity log,
   * indexing the record answers `undefined` and both `meta.colour` and the
   * destructure behind the subject link dereference it inside a render — which,
   * with no error boundary over the feed, is the error page rather than one row.
   */
  it('falls back to a neutral, unlinked marker for a type it has never seen', () => {
    const meta = interactionEntityMeta('Grants')

    expect(meta.colour).toBeTruthy()
    expect(meta.route).toBeNull()
    expect(meta.resource).toBeNull()
  })

  it('still resolves the known types through the accessor', () => {
    for (const type of INTERACTION_ENTITY_TYPES) {
      expect(interactionEntityMeta(type)).toBe(INTERACTION_ENTITY_META[type])
    }
  })

  /** The unknown marker must not borrow a module's hue, or it reads as that module. */
  it('gives the unknown marker a colour no module uses', () => {
    const modules = INTERACTION_ENTITY_TYPES.map((t) => INTERACTION_ENTITY_META[t].colour)

    expect(modules).not.toContain(interactionEntityMeta('Grants').colour)
  })

  /**
   * `dot` is a SOLID fill and `colour` is a chip, and the filter needs the first.
   *
   * A chip carries its hue in a `-50` background and its contrast in a foreground
   * for the label on top. On the filter's empty dot the foreground half is inert,
   * leaving the tint alone at roughly 1.05:1 against the dropdown — against the
   * 3:1 WCAG 2.1 SC 1.4.11 asks of a non-text cue. These pin the two apart so the
   * dot cannot be "simplified" back onto the chip.
   */
  it('gives every module a solid dot distinct from its chip', () => {
    for (const type of INTERACTION_ENTITY_TYPES) {
      const { colour, dot } = INTERACTION_ENTITY_META[type]

      expect(dot).not.toBe(colour)
      // A fill only: a foreground class here would be the chip creeping back.
      expect(dot).not.toMatch(/text-/)
      // The weights the contrast measurement settled on, light and dark.
      expect(dot).toMatch(/^bg-[a-z]+-600 dark:bg-[a-z]+-400$/)
    }
  })

  it('gives the unknown type a solid dot too, so it is a mark rather than a gap', () => {
    const { dot } = interactionEntityMeta('Grants')

    expect(dot).toBeTruthy()
    expect(dot).not.toMatch(/text-/)
    expect(INTERACTION_ENTITY_TYPES.map((t) => INTERACTION_ENTITY_META[t].dot)).not.toContain(dot)
  })
})
