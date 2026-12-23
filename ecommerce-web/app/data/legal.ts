// نصوص الخصوصية والشروط: مبنية على ما يفعله المتجر فعلياً. حدّثها إذا تغيّر أي شيء من هذا.
export type LegalSection = { title: string; body: string[] }
export type LegalDoc = { updated: string; intro: string; sections: LegalSection[] }

const EMAIL = 'dr@drseoulbeauty.store'
const PHONE = '07500157600'

export const privacyDoc: Record<'ar' | 'en', LegalDoc> = {
  ar: {
    updated: 'آخر تحديث: 23 كانون الأول 2026',
    intro: 'توضح هذه الصفحة البيانات التي يجمعها متجر DR SEOUL BEAUTY في الموقع والتطبيق، وسبب جمعها، وكيف تحذفها.',
    sections: [
      { title: 'البيانات التي نجمعها', body: [
        'بيانات الحساب: الاسم ورقم الهاتف والبريد الإلكتروني حسب ما تكتبه عند التسجيل، وكلمة المرور محفوظة بشكل مشفّر لا يمكننا قراءته.',
        'بيانات الاستخدام داخل حسابك: الطلبات، المفضلة، التقييمات، النقاط، الهدايا والكوبونات، وكود المشاركة.',
        'عند استخدام كوبون: معرّف عشوائي للجهاز نحفظه بشكل مشفّر حتى لا يُستخدم الكوبون أكثر من المسموح.',
        'سجل زيارات وصفحات المنتجات التي تمت مشاهدتها. الموقع يستخدم أيضاً Google Analytics لقياس الزيارات.',
      ] },
      { title: 'لماذا نستخدمها', body: [
        'لتنفيذ طلباتك والتواصل معك بشأنها، وتشغيل النقاط والكوبونات، وعرض طلباتك ومفضلتك، وحماية المتجر من سوء الاستخدام، وتحسين الخدمة.',
        'لا نبيع بياناتك الشخصية.',
      ] },
      { title: 'الطلب عبر واتساب', body: [
        'عند إتمام الطلب نحفظه في المتجر ثم نفتح لك واتساب برسالة تحتوي تفاصيله. المحادثة نفسها تخضع لسياسة خصوصية واتساب.',
      ] },
      { title: 'الجهات التي تشغّل خدمتنا', body: [
        'نستخدم مزودي استضافة لتشغيل المتجر وحفظ بياناته: Vercel للموقع، Fly.io للخادم، Neon لقاعدة البيانات، وCloudflare للصور. قد تُحفظ البيانات على خوادم خارج العراق.',
      ] },
      { title: 'حذف حسابك', body: [
        'يمكنك حذف حسابك بنفسك من صفحة «حسابي» في الموقع أو التطبيق.',
        'عند الحذف نزيل اسمك وهاتفك وبريدك وكلمة مرورك، ونحذف تقييماتك ومفضلتك ونقاطك وهداياك. نحتفظ بسجل الطلبات السابقة لأغراض الحسابات بدون بياناتك الشخصية. الحذف نهائي ولا يمكن التراجع عنه.',
      ] },
      { title: 'تواصل معنا', body: [`لأي سؤال أو طلب يخص بياناتك: ${EMAIL} أو ${PHONE}.`] },
    ],
  },
  en: {
    updated: 'Last updated: 23 December 2026',
    intro: 'This page explains what data the DR SEOUL BEAUTY website and app collect, why, and how to delete it.',
    sections: [
      { title: 'Data we collect', body: [
        'Account details: the name, phone number and email you enter when signing up. Your password is stored hashed, so we cannot read it.',
        'Activity in your account: orders, favorites, reviews, points, gifts, coupons and your referral code.',
        'When you use a coupon: a random device identifier, stored hashed, so a coupon is not used more often than allowed.',
        'A record of visits and viewed products. The website also uses Google Analytics to measure traffic.',
      ] },
      { title: 'Why we use it', body: [
        'To fulfil your orders and contact you about them, run points and coupons, show your orders and favorites, protect the store from abuse, and improve the service.',
        'We do not sell your personal data.',
      ] },
      { title: 'Ordering through WhatsApp', body: ['When you check out we save the order, then open WhatsApp with its details. The chat itself is covered by WhatsApp’s privacy policy.'] },
      { title: 'Who runs our service', body: ['We use hosting providers to run the store and hold its data: Vercel for the website, Fly.io for the server, Neon for the database and Cloudflare for images. Data may be stored outside Iraq.'] },
      { title: 'Deleting your account', body: [
        'You can delete your account yourself from the “My account” page on the website or in the app.',
        'We then remove your name, phone, email and password, and delete your reviews, favorites, points and gifts. Past orders are kept for accounting without your personal details. Deletion is permanent.',
      ] },
      { title: 'Contact us', body: [`For any question or request about your data: ${EMAIL} or ${PHONE}.`] },
    ],
  },
}

export const termsDoc: Record<'ar' | 'en', LegalDoc> = {
  ar: {
    updated: 'آخر تحديث: 23 كانون الأول 2026',
    intro: 'باستخدامك موقع أو تطبيق DR SEOUL BEAUTY فأنت توافق على هذه الشروط.',
    sections: [
      { title: 'الطلبات', body: [
        'يُسجَّل طلبك في المتجر ثم يُكمَل عبر واتساب، ولا يُعد مؤكداً إلا بعد تأكيده من فريقنا وتأكيد توفر المنتجات.',
        'أجور التوصيل وموعده وطريقة الدفع يتم الاتفاق عليها عند تأكيد الطلب.',
      ] },
      { title: 'الأسعار والتوفر', body: ['الأسعار بالدينار العراقي وقد تتغير هي والكميات المتوفرة في أي وقت قبل تأكيد الطلب.'] },
      { title: 'الكوبونات والنقاط', body: ['لكل كوبون شروطه مثل الحد الأدنى للطلب ومدة الصلاحية وعدد مرات الاستخدام. النقاط ليست نقوداً ولا تُستبدل بمبلغ نقدي، ويمكن إلغاء ما يُكتسب منها بطرق غير صحيحة.'] },
      { title: 'حسابك', body: ['أنت مسؤول عن صحة معلوماتك والحفاظ على كلمة مرورك. يمكنك حذف حسابك في أي وقت من صفحة «حسابي».'] },
      { title: 'التقييمات', body: ['اكتب رأيك الحقيقي بدون إساءة أو بيانات تخص غيرك. يحق للإدارة حذف ما يخالف ذلك.'] },
      { title: 'استخدام المنتجات', body: ['منتجاتنا للعناية والتجميل وليست بديلاً عن استشارة الطبيب. اقرأ المكونات وجرّب المنتج على جزء صغير من البشرة أولاً، وأوقف استخدامه إذا ظهر تحسس.'] },
      { title: 'مشكلة في طلبك؟', body: [`تواصل معنا بأقرب وقت على ${PHONE} أو ${EMAIL}.`] },
    ],
  },
  en: {
    updated: 'Last updated: 23 December 2026',
    intro: 'By using the DR SEOUL BEAUTY website or app you agree to these terms.',
    sections: [
      { title: 'Orders', body: [
        'Your order is recorded in the store and completed through WhatsApp. It is confirmed only once our team confirms it and product availability.',
        'Delivery fee, delivery time and payment method are agreed when the order is confirmed.',
      ] },
      { title: 'Prices and availability', body: ['Prices are in Iraqi dinars. Prices and stock may change at any time before an order is confirmed.'] },
      { title: 'Coupons and points', body: ['Each coupon has its own conditions, such as minimum order, validity and number of uses. Points are not money and cannot be exchanged for cash; points gained improperly may be cancelled.'] },
      { title: 'Your account', body: ['You are responsible for keeping your details correct and your password safe. You can delete your account at any time from the “My account” page.'] },
      { title: 'Reviews', body: ['Write your honest opinion, without abuse or other people’s personal data. We may remove reviews that break this rule.'] },
      { title: 'Using the products', body: ['Our products are for care and beauty and do not replace medical advice. Read the ingredients, test on a small area first, and stop if irritation appears.'] },
      { title: 'A problem with your order?', body: [`Contact us as soon as possible on ${PHONE} or ${EMAIL}.`] },
    ],
  },
}
