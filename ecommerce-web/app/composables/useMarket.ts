export type Market = {
  id: string
  code: string
  nameAr: string
  nameEn?: string
  flagUrl?: string
  isActive?: boolean
}
/** دولة داخل لوحة الإدارة: full = الدولة كاملة، وإلا categories = الأقسام المسموحة فقط */
export type AdminMarket = Market & { full: boolean; categories: string[] }

/**
 * الدولة/السوق المختار. محفوظ بكوكي `market`، والـ BFF يضيفه تلقائياً لطلبات
 * المنتجات والأقسام والبراندات والبكجات، للموقع ولوحة الإدارة معاً.
 */
export function useMarket() {
  const api = useApi()
  const saved = useCookie<string | null>('market', { default: () => null, path: '/' })
  // دولة هذه الصفحة المفتوحة، تبقى ثابتة حتى لو تبويب ثاني غيّر الكوكي
  const code = useState<string>('market-code', () => String(saved.value || ''))
  const markets = useState<Market[]>('markets', () => [])
  const adminMarkets = useState<AdminMarket[]>('admin-markets', () => [])

  const current = computed(() => markets.value.find((m) => m.code === code.value) || markets.value.find((m) => m.isActive !== false) || null)
  const currentAdmin = computed(() => adminMarkets.value.find((m) => m.code === code.value) || null)

  function save(next: string) {
    document.cookie = `market=${encodeURIComponent(next)}; path=/; max-age=31536000; samesite=lax`
  }

  async function load(force = false) {
    if (markets.value.length && !force) return
    try {
      const res = await api.get<Market[]>('/markets')
      markets.value = Array.isArray(res) ? res : []
    } catch {
      // بدون قائمة الدول يبقى المتجر يشتغل على الدولة الأساسية
    }
  }

  /** دول لوحة الإدارة. إذا الدولة المحفوظة خارج صلاحية المستخدم ننتقل لأول دولة له. */
  async function loadAdmin() {
    adminMarkets.value = await api.get<AdminMarket[]>('/admin/my-markets')
    if (!currentAdmin.value && adminMarkets.value.length) code.value = adminMarkets.value[0]!.code
    if (code.value) save(code.value)
  }

  /** يحفظ الدولة ويعيد تحميل الصفحة، فما يبقى أي شي من الدولة السابقة على الشاشة. */
  function select(next: string, path?: string) {
    save(next)
    if (path) window.location.assign(path)
    else window.location.reload()
  }

  return { code, markets, adminMarkets, current, currentAdmin, save, load, loadAdmin, select }
}
