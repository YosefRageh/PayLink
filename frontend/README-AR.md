# PayLink Frontend V2

واجهة Frontend مستقلة لمشروع PayLink، مبنية باستخدام HTML وCSS وJavaScript بدون Framework أو dependencies خارجية.

## تشغيل الواجهة

1. فك ضغط `paylink-frontend-v2.zip`.
2. افتح مجلد `paylink-frontend-v2` في Visual Studio.
3. افتح `index.html` في المتصفح للمعاينة.
4. لتجربة طلبات الـ API، شغّل PayLink Backend وتأكد أن عنوانه صحيح من **Connection settings** داخل الواجهة.

العنوان الافتراضي:

`http://localhost:8080`

> فتح الصفحة مباشرة من `file://` مناسب لمعاينة التصميم، لكن طلبات الـ API قد تتأثر بقيود المتصفح وCORS. عند اختبار التكامل استخدم Web Server محليًا واضبط CORS في الـ Backend وفق الـ Origin المستخدم. لم يتم تعديل الـ Backend ضمن هذه الحزمة.

## الوظائف الموجودة

- Responsive layout لأحجام الشاشات المختلفة، مع قائمة جانبية تتحول لقائمة موبايل.
- Light mode وDark mode مع حفظ الاختيار.
- فحص `GET /health`.
- طلب تسعير `POST /api/payments/quote` بالحقول `billerServiceId` و`amount`.
- إرسال `POST /api/payments` بالحقول `walletId` و`billerServiceId` و`amount` مع Header باسم `Idempotency-Key`.
- رفع ملف NetCo إلى `POST /api/reconciliation/netco/reconcile` باستخدام multipart field باسم `settlementFile`.
- عرض استجابة الـ API أو الخطأ كما عاد من الخادم.

## ملاحظات التكامل

- يجب إدخال `Wallet ID` و`Biller Service ID` صالحين بصيغة UUID وموجودين بالفعل في قاعدة البيانات.
- لم تتم إضافة بيانات معاملات وهمية أو أرصدة وهمية.
- الواجهة لا تنشئ Wallets أو Biller Services؛ لا توجد في العقد المتاح endpoints لهذا الغرض.
- لم يتم وضع أي API secrets أو callback secrets داخل المتصفح.
- `Idempotency-Key` يُنشأ عند إرسال الطلب ويُحتفظ به عند فشل المحاولة لإتاحة إعادة المحاولة بنفس المفتاح. إذا تغيّرت بيانات الدفع، يُنشأ مفتاح جديد.
- نجاح HTTP يعني أن الخادم أعاد استجابة ناجحة، وليس بالضرورة أن حالة الدفع النهائية أصبحت `Completed`. راجع جسم الاستجابة وحالة المعاملة من الـ Backend.

## الملفات

- `index.html` — بنية الواجهة.
- `styles.css` — التصميم والـ responsive breakpoints والـ themes.
- `app.js` — التفاعلات والربط مع الـ API.
