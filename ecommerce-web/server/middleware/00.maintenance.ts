// وضع الصيانة: الموقع كله يعرض صفحة وحدة.
// حتى يرجع الموقع: غيّر القيمة إلى false وانشر.
const MAINTENANCE = true

const page = `<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="theme-color" content="#ffffff">
<title>تحت الصيانة | DR SEOUL BEAUTY</title>
<link rel="icon" href="/favicon.ico?v=drseoul-20260605">
<style>
*{box-sizing:border-box;margin:0}
body{min-height:100vh;min-height:100dvh;display:grid;place-items:center;padding:24px;background:#fff;color:#121218;text-align:center;font-family:ui-sans-serif,system-ui,-apple-system,"Segoe UI",Roboto,"Noto Sans Arabic",Arial,sans-serif}
img{display:block;width:min(280px,70vw);height:auto;margin:0 auto 24px}
h1{font-size:clamp(30px,7vw,44px);line-height:1.4}
p{margin-top:12px;font-size:18px;line-height:1.8;color:#5c5c6c}
</style>
</head>
<body>
<main>
<img src="/icon-512.png" width="512" height="512" alt="DR SEOUL BEAUTY">
<h1>الموقع تحت الصيانة</h1>
<p>نرجع لكم قريباً</p>
<p lang="en" dir="ltr">Under maintenance. We will be back soon.</p>
</main>
</body>
</html>`

export default defineEventHandler((event) => {
  if (!MAINTENANCE) return
  const path = getRequestURL(event).pathname
  // نتركه حتى تبقى محركات البحث تعرف إن التوقف مؤقت
  if (path === '/robots.txt') return

  // 503 = توقف مؤقت، حتى ما يطيح ترتيب الموقع بالبحث
  setResponseStatus(event, 503)
  setResponseHeader(event, 'retry-after', 3600)
  setResponseHeader(event, 'cache-control', 'no-store')
  if (path.startsWith('/api/')) return { message: 'الموقع تحت الصيانة' }
  setResponseHeader(event, 'content-type', 'text/html; charset=utf-8')
  return page
})
