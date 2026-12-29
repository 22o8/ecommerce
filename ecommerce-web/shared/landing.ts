export const APP_LANDING_ONLY = true

/** الصفحات المفتوحة والموقع بوضع الواجهة: لوحة الأدمن وتسجيل الدخول فقط */
export const isOpenPage = (path: string) => /^\/(admin|login)(\/|$)/i.test(path)
