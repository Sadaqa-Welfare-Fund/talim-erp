/**
 * File format presentation, derived from a document's CONTENT TYPE.
 *
 * FROM THE FORMAT, NOT THE DOCUMENT TYPE, and that is forced rather than
 * preferred. The obvious design — an icon per document type, so a passport gets
 * an id-card and a contract gets a document — is what the reference
 * implementation does, and it can do it because its document types are a fixed
 * enum in code. Here `documentType` is a DYNAMIC CATALOGUE: an administrator
 * creates "MoU", "Due diligence", anything. There are no keys to map an icon
 * onto.
 *
 * The content type is the honest alternative, and unusually trustworthy: the
 * backend SNIFFS it from the file's bytes and ignores what the browser declared.
 * A PDF uploaded as `image/png` is stored and reported as `application/pdf`, so
 * the icon describes the file even when the upload lied.
 *
 * The document type still shows — as a chip, in the documents module's colour.
 */

const WORD = 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'
const SPREADSHEET = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'

/**
 * The seven formats the API accepts. Anything else was refused at upload, so a
 * stored document is always one of these — but the fallback stays, because a
 * format added to the backend's allowlist later would otherwise render nothing.
 */
const FORMAT_ICONS: { match: (t: string) => boolean, icon: string, label: string, tone: string }[] = [
  { match: (t) => t === 'application/pdf', icon: 'i-tabler-file-type-pdf', label: 'PDF', tone: 'text-red-600 dark:text-red-400' },
  { match: (t) => t.startsWith('image/'), icon: 'i-lucide-image', label: 'Image', tone: 'text-amber-700 dark:text-amber-400' },
  {
    match: (t) => t === WORD,
    icon: 'i-tabler-file-type-doc',
    label: 'Word document',
    tone: 'text-sky-700 dark:text-sky-400',
  },
  {
    match: (t) => t === SPREADSHEET,
    icon: 'i-tabler-file-type-xls',
    label: 'Spreadsheet',
    tone: 'text-green-700 dark:text-green-400',
  },
  { match: (t) => t === 'text/csv', icon: 'i-lucide-table', label: 'CSV', tone: 'text-violet-700 dark:text-violet-400' },
]

const FALLBACK = { icon: 'i-lucide-file', label: 'File', tone: 'text-surface-400' } as const

/** What a format looks like on screen: icon, human name, and the text colour the icon takes. */
export interface FormatPresentation {
  icon: string
  label: string
  tone: string
}

/** Icon, a human format name and its tone for a stored content type. */
export function formatOf(contentType: string): FormatPresentation {
  const hit = FORMAT_ICONS.find((f) => f.match(contentType))
  return hit ? { icon: hit.icon, label: hit.label, tone: hit.tone } : { ...FALLBACK }
}

/** Content type by extension, for a picked file whose `type` the browser left empty. */
const TYPE_BY_EXTENSION: Record<string, string> = {
  '.pdf': 'application/pdf',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.docx': WORD,
  '.xlsx': SPREADSHEET,
  '.csv': 'text/csv',
}

/**
 * The format of a file JUST PICKED, before the server has sniffed it. The browser's declared type when it gave
 * one, else the extension — some platforms report CSV (and the odd image) with an empty `type`. Presentation
 * only: the stored `contentType` is the authority once uploaded.
 */
export function formatOfPicked(file: File): FormatPresentation {
  return formatOf(contentTypeOfPicked(file))
}

/** A picked file's content type: the browser's, else read from the extension; '' when neither says. */
export function contentTypeOfPicked(file: File): string {
  if (file.type) return file.type
  const dot = file.name.lastIndexOf('.')
  const ext = dot > 0 ? file.name.slice(dot).toLowerCase() : ''
  return TYPE_BY_EXTENSION[ext] ?? ''
}

/**
 * Whether this format can be shown inline.
 *
 * IMAGES ONLY, and the reason is one header. Every content response carries
 * `Content-Disposition: attachment`, which an `<img>` ignores — images render —
 * while a navigation honours it and downloads instead. So an image previews from
 * the content URL and a PDF cannot, however it is embedded.
 *
 * That header is a deliberate backend decision, not an oversight: "always
 * attachment, never renders inline, not even an image". Rendering a PDF inline
 * would mean overriding it from the frontend. If PDF preview is wanted, the
 * backend offering an inline variant is the route — and then the browser's own
 * viewer in a full tab beats any modal embed.
 *
 * PDFs will be most of the corpus in this app. This preview covers the minority
 * format on purpose; download is one click from every row.
 */
export function isPreviewable(contentType: string): boolean {
  return contentType.startsWith('image/')
}

/**
 * The file icon for the formats people know by their mark — PDF, Word, Excel —
 * served from `public/file-icons/`. Null for the rest, which keep `formatOf`'s
 * glyph, and for images, which show themselves.
 */
const FILE_ICONS: Record<string, string> = {
  'application/pdf': '/file-icons/pdf.svg',
  [WORD]: '/file-icons/word.svg',
  [SPREADSHEET]: '/file-icons/excel.svg',
}

export function fileIconOf(contentType: string): string | null {
  return FILE_ICONS[contentType] ?? null
}
