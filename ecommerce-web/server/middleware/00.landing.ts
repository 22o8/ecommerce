// الموقع متوقف: واجهة "تحت التطوير" فقط، وتبقى لوحة الأدمن وتسجيل الدخول شغالة.
// الصفحة تنبني مرة وحدة وقت النشر كملف ثابت (nuxt.config.ts)، فالزيارات ما تشغل السيرفر.
// حتى يرجع المتجر الكامل: غيّر القيمة بملف shared/landing.ts إلى false وانشر.
import { APP_LANDING_ONLY, isOpenPage } from '../../shared/landing'

const PAGE = `<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="theme-color" content="#ffffff">
<title>DR SEOUL BEAUTY | تحت التطوير</title>
<meta name="description" content="DR SEOUL BEAUTY، الموقع تحت التطوير.">
<meta property="og:title" content="DR SEOUL BEAUTY">
<meta property="og:description" content="تحت التطوير">
<meta property="og:image" content="https://drseoulbeauty.store/og-image.png">
<link rel="canonical" href="https://drseoulbeauty.store/">
<link rel="icon" href="/favicon.ico?v=drseoul-20260605">
<style>
*{box-sizing:border-box;margin:0}
body{min-height:100vh;min-height:100dvh;display:grid;place-items:center;padding:32px 24px;background:#fff;color:#121218;text-align:center;font-family:ui-sans-serif,system-ui,-apple-system,"Segoe UI",Roboto,"Noto Sans Arabic",Arial,sans-serif}
img{display:block;width:min(280px,68vw);height:auto;margin:0 auto 12px}
h1{font-size:clamp(28px,7vw,40px);line-height:1.45}
</style>
</head>
<body>
<main>
<img src="/icon-512.png" width="512" height="512" alt="DR SEOUL BEAUTY">
<h1>تحت التطوير</h1>
</main>
</body>
</html>`

export default defineEventHandler((event) => {
  if (!APP_LANDING_ONLY) return
  const path = getRequestURL(event).pathname
  // السيرفر نفسه يتحقق من صلاحية كل طلب يمر من /api
  if (path === '/robots.txt' || path.startsWith('/api/') || path.startsWith('/_')) return
  if (isOpenPage(path)) {
    setResponseHeader(event, 'x-robots-tag', 'noindex, nofollow')
    return
  }

  setResponseHeader(event, 'cache-control', 'no-store')
  // تحويل مؤقت (302) حتى نكدر نرجع الصفحات القديمة بدون ما تتأثر الروابط
  if (path !== '/') return sendRedirect(event, '/', 302)

  setResponseHeader(event, 'content-type', 'text/html; charset=utf-8')
  return PAGE
})
