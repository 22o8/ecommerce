// الموقع صار واجهة تعريفية بالتطبيق فقط، وتبقى لوحة الأدمن وتسجيل الدخول شغالة.
// حتى يرجع المتجر الكامل: غيّر القيمة بملف shared/landing.ts إلى false وانشر.
import { APP_LANDING_ONLY, isOpenPage } from '../../shared/landing'

const page = (whatsapp: string, instagram: string, email: string) => `<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="theme-color" content="#ffffff">
<title>تطبيق DR SEOUL BEAUTY</title>
<meta name="description" content="تطبيق DR SEOUL BEAUTY لمنتجات العناية والتجميل الكورية. قريباً على iPhone و Android.">
<meta property="og:title" content="تطبيق DR SEOUL BEAUTY">
<meta property="og:description" content="منتجات العناية والتجميل الكورية. قريباً على iPhone و Android.">
<meta property="og:image" content="https://drseoulbeauty.store/og-image.png">
<link rel="canonical" href="https://drseoulbeauty.store/">
<link rel="icon" href="/favicon.ico?v=drseoul-20260605">
<style>
*{box-sizing:border-box;margin:0}
body{min-height:100vh;min-height:100dvh;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:40px;padding:32px 24px;background:#fff;color:#121218;text-align:center;font-family:ui-sans-serif,system-ui,-apple-system,"Segoe UI",Roboto,"Noto Sans Arabic",Arial,sans-serif}
main{max-width:520px}
img{display:block;width:min(260px,66vw);height:auto;margin:0 auto 16px}
h1{font-size:clamp(28px,7vw,40px);line-height:1.45;text-wrap:balance}
p{margin-top:12px;font-size:18px;line-height:1.8;color:#5c5c6c;text-wrap:balance}
ul{display:flex;flex-wrap:wrap;justify-content:center;gap:12px;margin-top:28px;padding:0;list-style:none}
li{min-width:200px;padding:14px 20px;border:1px solid #e2e4f2;border-radius:16px;font-size:15px;color:#5c5c6c}
li b{display:block;font-size:19px;color:#121218}
footer{display:flex;flex-wrap:wrap;justify-content:center;gap:8px 24px}
a{padding:10px 4px;color:#be1a63;font-size:16px;font-weight:600;text-decoration:none}
a:hover{text-decoration:underline}
a:focus-visible{outline:2px solid #be1a63;outline-offset:2px;border-radius:6px}
</style>
</head>
<body>
<main>
<img src="/icon-512.png" width="512" height="512" alt="DR SEOUL BEAUTY">
<h1>متجرنا صار تطبيق</h1>
<p>منتجات العناية والتجميل الكورية، تتسوقها وتتابع طلباتك من موبايلك.</p>
<ul>
<li>قريباً على<b dir="ltr">App Store</b></li>
<li>قريباً على<b dir="ltr">Google Play</b></li>
</ul>
</main>
<footer>
<a href="https://wa.me/${whatsapp}">واتساب</a>
<a href="${instagram}">إنستغرام</a>
<a href="mailto:${email}">الإيميل</a>
</footer>
</body>
</html>`

const attr = (v: unknown) => String(v ?? '').replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;')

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

  const c = useRuntimeConfig(event).public
  setResponseHeader(event, 'content-type', 'text/html; charset=utf-8')
  return page(attr(c.whatsappNumber), attr(c.instagramUrl), attr(c.supportEmail))
})
