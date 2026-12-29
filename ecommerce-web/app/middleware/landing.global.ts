import { APP_LANDING_ONLY, isOpenPage } from '../../shared/landing'

// التنقل داخل المتصفح ما يمر على السيرفر، فنمنع هنا فتح صفحات المتجر القديمة من لوحة الأدمن.
export default defineNuxtRouteMiddleware((to) => {
  if (import.meta.client && APP_LANDING_ONLY && !isOpenPage(to.path)) return navigateTo('/', { external: true })
})
