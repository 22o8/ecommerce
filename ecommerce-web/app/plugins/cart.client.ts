/**
 * السلة موحدة بين المتاجر وتنحفظ بالمتصفح، لأن تبديل المتجر يعيد تحميل الصفحة.
 * السعر والكمية يتأكد منها السيرفر عند الطلب.
 */
export default defineNuxtPlugin((nuxtApp) => {
  const KEY = 'cart_items'
  const items = useState<any[]>('cart_items', () => [])

  function restore() {
    try {
      const saved = JSON.parse(localStorage.getItem(KEY) || '[]')
      if (Array.isArray(saved)) items.value = saved.filter((x) => x?.id && Number(x.quantity) > 0)
    } catch {
      // بيانات تالفة: نبدأ بسلة فارغة
    }
  }

  // بعد اكتمال أول رسم: قبله ترجع القيم المرسلة من السيرفر (سلة فارغة) وتمسح المحفوظ
  nuxtApp.hooks.hookOnce('app:suspense:resolve', () => {
    if (!items.value.length) restore()
    watch(items, (v) => {
      try {
        localStorage.setItem(KEY, JSON.stringify(v))
      } catch {
        // التخزين مقفل: تبقى السلة لهذه الصفحة فقط
      }
    }, { deep: true, flush: 'sync' })
    // تبويب ثاني عدّل السلة
    window.addEventListener('storage', (e) => { if (e.key === KEY && e.newValue !== JSON.stringify(items.value)) restore() })
  })
})
