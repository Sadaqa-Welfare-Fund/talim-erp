import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

/**
 * The inline create's contract, driven through a fake backend that behaves like the real one:
 *   - the directory (`GET /api/srm/catalogues?types=tag`) lists ACTIVE rows only;
 *   - the create (`POST /api/srm/catalogues/tags`) answers 201 with no body and SILENTLY SKIPS a name that already
 *     exists — retired rows included — exactly as `CreateTagsCommandHandler` does;
 *   - the admin list (`GET /api/srm/catalogues/tags`) carries retired rows.
 */
const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const permissions = vi.hoisted(() => new Set<string>())
const confirmMock = vi.hoisted(() => vi.fn())
const toastInfo = vi.hoisted(() => vi.fn())

mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (key: string) => permissions.has(key) }))
mockNuxtImport('useAppConfirm', () => () => ({ require: confirmMock }))
mockNuxtImport('useAppToast', () => () => ({ info: toastInfo, success: vi.fn(), error: vi.fn(), warn: vi.fn() }))

import { useInlineCatalogueCreate } from '~~/layers/catalogues/composables/useInlineCatalogueCreate'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

const MANAGE = 'srm:catalogues.manage'
const READ = 'srm:catalogues.read'
const DIRECTORY = '/api/srm/catalogues'
const ADMIN = '/api/srm/catalogues/tags'

interface Row { id: string, name: string, isActive: boolean }
let rows: Row[]
let nextId: number

function adminRow(r: Row) {
  return { ...r, createdOnUtc: '2026-01-01T00:00:00Z', createdBy: null, lastModifiedOnUtc: null, lastModifiedBy: null }
}

function forbidden() {
  return Object.assign(new Error('Forbidden'), { statusCode: 403 })
}

beforeEach(async () => {
  setActivePinia(createPinia())
  rows = [{ id: 't1', name: 'Education', isActive: true }]
  nextId = 100
  permissions.clear()
  permissions.add(MANAGE)
  permissions.add(READ)
  getMock.mockReset().mockImplementation(async (url: string) => {
    if (url === DIRECTORY) return { tag: rows.filter((r) => r.isActive).map((r) => ({ id: r.id, name: r.name, code: null })) }
    if (url === ADMIN) return rows.map(adminRow)
    throw new Error(`unexpected GET ${url}`)
  })
  postMock.mockReset().mockImplementation(async (_url: string, body: { name: string }[]) => {
    for (const { name } of body) {
      if (!rows.some((r) => r.name.toLowerCase() === name.toLowerCase())) rows.push({ id: `t${nextId++}`, name, isActive: true })
    }
  })
  putMock.mockReset().mockImplementation(async (url: string, body: { name: string, isActive: boolean }) => {
    const row = rows.find((r) => url.endsWith(`/${r.id}`))!
    Object.assign(row, body)
  })
  confirmMock.mockReset()
  toastInfo.mockReset()
  await useCataloguesStore().ensureLoaded(['tag'])
  getMock.mockClear()
})

const posts = () => postMock.mock.calls.length

describe('useInlineCatalogueCreate — guards', () => {
  it('refuses a catalogue that carries a code', () => {
    expect(() => useInlineCatalogueCreate('country' as never, 'country')).toThrow()
  })

  it('refuses the parented city catalogue', () => {
    expect(() => useInlineCatalogueCreate('city' as never, 'city')).toThrow()
  })

  it('offers nothing without the manage grant', () => {
    permissions.delete(MANAGE)
    const inline = useInlineCatalogueCreate('tag', 'tag')
    expect(inline.canCreate.value).toBe(false)
    expect(inline.offersCreate('Health')).toBe(false)
  })

  it('creates nothing without the manage grant', async () => {
    permissions.delete(MANAGE)
    const inline = useInlineCatalogueCreate('tag', 'tag')
    expect(await inline.create('Health')).toBeNull()
    expect(posts()).toBe(0)
  })
})

describe('useInlineCatalogueCreate — offersCreate', () => {
  it('offers a name the directory lacks, even when it partly matches one', () => {
    expect(useInlineCatalogueCreate('tag', 'tag').offersCreate('Edu')).toBe(true)
  })

  it('does not offer a name the directory has, whatever its case and spacing', () => {
    expect(useInlineCatalogueCreate('tag', 'tag').offersCreate('  education ')).toBe(false)
  })

  it('does not offer a blank term', () => {
    expect(useInlineCatalogueCreate('tag', 'tag').offersCreate('   ')).toBe(false)
  })
})

describe('useInlineCatalogueCreate — create', () => {
  it('returns the existing row for a name the directory has, without posting', async () => {
    const inline = useInlineCatalogueCreate('tag', 'tag')
    expect(await inline.create('EDUCATION')).toBe('t1')
    expect(posts()).toBe(0)
  })

  it('posts the canonical name and returns the new row', async () => {
    const inline = useInlineCatalogueCreate('tag', 'tag')
    const id = await inline.create('  Water   and  sanitation ')

    expect(postMock).toHaveBeenCalledWith(ADMIN, [{ name: 'Water and sanitation' }], { forbidden: 'soft', toast: false })
    expect(id).toBe('t100')
  })

  it('refetches the directory without emptying it first', async () => {
    const store = useCataloguesStore()
    const invalidate = vi.spyOn(store, 'invalidate')
    const inline = useInlineCatalogueCreate('tag', 'tag')

    await inline.create('Health')

    expect(invalidate).not.toHaveBeenCalled()
    expect(store.options('tag').map((o) => o.name)).toEqual(['Education', 'Health'])
  })

  it('refuses a name over the catalogue limit without posting', async () => {
    const inline = useInlineCatalogueCreate('tag', 'tag')
    expect(await inline.create('x'.repeat(201))).toBeNull()
    expect(inline.error.value).toMatch(/200/)
    expect(posts()).toBe(0)
  })

  it('posts once on a double submit', async () => {
    const inline = useInlineCatalogueCreate('tag', 'tag')
    const [a, b] = await Promise.all([inline.create('Health'), inline.create('Health')])

    expect(posts()).toBe(1)
    expect([a, b]).toContain('t100')
    expect([a, b]).toContain(null)
  })

  it('stops offering create while a create is in flight', async () => {
    const inline = useInlineCatalogueCreate('tag', 'tag')
    const pending = inline.create('Health')
    expect(inline.offersCreate('Other')).toBe(false)
    await pending
    expect(inline.offersCreate('Other')).toBe(true)
  })

  it('takes the row a concurrent create left behind when ours failed', async () => {
    postMock.mockImplementationOnce(async () => {
      rows.push({ id: 'race', name: 'Health', isActive: true })
      throw Object.assign(new Error('Server error'), { statusCode: 500 })
    })
    const inline = useInlineCatalogueCreate('tag', 'tag')

    expect(await inline.create('Health')).toBe('race')
    expect(inline.error.value).toBe('')
  })

  it('reports a failed create that left nothing behind', async () => {
    postMock.mockRejectedValueOnce(Object.assign(new Error('Server error'), { statusCode: 500 }))
    const inline = useInlineCatalogueCreate('tag', 'tag')

    expect(await inline.create('Health')).toBeNull()
    expect(inline.error.value).toMatch(/Health/)
  })

  it('reports a revoked grant in its own words, without navigating', async () => {
    postMock.mockRejectedValueOnce(forbidden())
    const inline = useInlineCatalogueCreate('tag', 'tag')

    expect(await inline.create('Health')).toBeNull()
    expect(inline.error.value).toMatch(/permission/i)
  })
})

describe('useInlineCatalogueCreate — a retired name (the create was skipped)', () => {
  beforeEach(() => {
    rows.push({ id: 'old', name: 'Health', isActive: false })
  })

  function acceptConfirm() {
    confirmMock.mockImplementationOnce((opts: { accept: () => Promise<void> | void, onHide?: () => void }) => {
      void Promise.resolve(opts.accept()).then(() => opts.onHide?.())
    })
  }

  it('asks before restoring, and restores on accept', async () => {
    acceptConfirm()
    const inline = useInlineCatalogueCreate('tag', 'tag')

    const id = await inline.create('health')

    expect(confirmMock).toHaveBeenCalledOnce()
    expect(putMock).toHaveBeenCalledWith(`${ADMIN}/old`, { name: 'Health', isActive: true }, { forbidden: 'soft', toast: false })
    expect(id).toBe('old')
    expect(toastInfo).toHaveBeenCalledOnce()
  })

  it('restores nothing when the user cancels', async () => {
    confirmMock.mockImplementationOnce((opts: { onHide?: () => void }) => opts.onHide?.())
    const inline = useInlineCatalogueCreate('tag', 'tag')

    expect(await inline.create('Health')).toBeNull()
    expect(putMock).not.toHaveBeenCalled()
    expect(inline.error.value).toBe('')
  })

  it('points to System Settings when the caller cannot read the admin list', async () => {
    permissions.delete(READ)
    const inline = useInlineCatalogueCreate('tag', 'tag')

    expect(await inline.create('Health')).toBeNull()
    expect(confirmMock).not.toHaveBeenCalled()
    expect(getMock).not.toHaveBeenCalledWith(ADMIN, undefined, expect.anything())
    expect(inline.error.value).toMatch(/retired/i)
    expect(inline.error.value).toMatch(/System Settings/)
  })

  it('points to System Settings when the admin list is refused', async () => {
    getMock.mockImplementation(async (url: string) => {
      if (url === ADMIN) throw forbidden()
      return { tag: rows.filter((r) => r.isActive).map((r) => ({ id: r.id, name: r.name, code: null })) }
    })
    const inline = useInlineCatalogueCreate('tag', 'tag')

    expect(await inline.create('Health')).toBeNull()
    expect(inline.error.value).toMatch(/System Settings/)
  })
})
