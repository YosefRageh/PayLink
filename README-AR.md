# PayLink — دليل التشغيل بالعربي

## تشغيل المشروع من الصفر

المطلوب على جهاز العضو:
- Windows 10/11.
- Git لنسخ المشروع من GitHub.
- Docker Desktop مع Linux Containers.
- اتصال بالإنترنت أول مرة لتنزيل صور Docker.

مش لازم تثبّت .NET SDK لتشغيل الموقع؛ تحتاج .NET 10 SDK فقط لو هتشغّل الاختبارات محليًا.

### 1. تنزيل المشروع

```powershell
git clone https://github.com/YosefRageh/PayLink.git
cd PayLink
```

### 2. تشغيل Docker Desktop

افتح Docker Desktop وانتظر لحد ما حالة Docker Engine تبقى Running.

### 3. تشغيل PayLink

من PowerShell داخل مجلد المشروع:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\start-paylink.ps1
```

السكريبت هيعمل تلقائيًا:
1. إنشاء ملف `.env` محلي بأسرار تجريبية عشوائية.
2. اختيار منافذ متاحة تلقائيًا عند أول تشغيل.
3. التحقق من إعدادات Docker Compose.
4. بناء صورة الـ API.
5. تشغيل SQL Server وانتظار حالته Healthy.
6. تشغيل EF Core Migrations وتجهيز البيانات الافتراضية.
7. انتظار استجابة `/health`.
8. فتح الموقع في المتصفح.

الرابط المعتاد هو `http://localhost:18080`، لكن لو المنفذ مشغول هيظهر رابط بديل في نتيجة السكريبت.

## الإيقاف وإعادة التشغيل

إيقاف آمن مع الاحتفاظ بقاعدة البيانات:

```powershell
.\stop-paylink.ps1
```

تشغيل مرة أخرى:

```powershell
.\start-paylink.ps1
```

عرض الحالة:

```powershell
.\status-paylink.ps1
```

**ممنوع استخدام `docker compose down -v` إلا لو المقصود حذف قاعدة البيانات التجريبية نهائيًا.**

## الاختبارات

لتشغيل الاختبارات تحتاج .NET 10 SDK:

```powershell
.\scripts\test-paylink.ps1
```

أو:

```powershell
dotnet test PayLink/PayLink.slnx -c Release
```

## الأسرار

ملف `.env` بيتولد محليًا لكل جهاز، وبيحتوي على كلمة مرور SQL Server ومفاتيح الـ Demo. الملف مستثنى من Git، فلا ترفعه ولا تبعته في المحادثات.

التكاملات الحالية Mocks تعليمية، ولذلك لا توجد Tokens حقيقية لمزوّدي دفع مطلوب تنزيلها. أي مفاتيح حقيقية مستقبلًا تتحط في GitHub Actions Secrets أو Secret Manager، مش في ملفات الكود.

## البيانات

كل جهاز ينشئ قاعدة بيانات محلية مستقلة في Docker Volume خاص به. الكود والـ Migrations والإعدادات الافتراضية مشتركة في GitHub، لكن حسابات العملاء والمدفوعات التجريبية لا تنتقل تلقائيًا بين أجهزة الفريق.

راجع `docs/demo-smoke-test.md` و`docs/api-endpoints.md` لباقي خطوات التجربة.

## حدود النسخة

PayLink هنا مشروع تعليمي ومحاكاة؛ لا يعالج مدفوعات حقيقية، ولا يتصل بمقدمي فواتير حقيقيين، ولا يرسل SMS أو Push فعليًا. تدفق إنشاء الحساب لا يحتوي على مصادقة كاملة، ولذلك لا يجب نشره على الإنترنت العام أو استخدام بيانات حقيقية.


## شغل الفريق وGitHub

- صاحب المستودع يضيف أعضاء الفريق كـ Collaborators لو المستودع Private.
- كل عضو يعمل `git clone` ويشغّل `start-paylink.ps1`.
- كل عضو يحصل على ملف `.env` وقاعدة بيانات محلية منفصلين. لا تنقل ملف `.env` أو قاعدة البيانات بين الأجهزة.
- كل مهمة تتنفذ في Branch منفصل، وبعدها Pull Request إلى `main`.
- لازم GitHub Actions ينجح قبل الدمج. فعّل حماية فرع `main` من إعدادات GitHub كما هو موضح في `docs/team-workflow.md`.


## تحديث مستودع Git الحالي

لو عندك نسخة Git موجودة بالفعل، استخدم سكريبت المزامنة الآمن بعد فك الحزمة داخل مجلدها:

```powershell
.\scripts\sync-release-to-existing-repo.ps1
```

السكريبت الافتراضي يستهدف `OneDrive\Desktop\Assin_SDA`، ويتأكد أن المستودع نظيف قبل النسخ. لا يعمل Commit أو Push تلقائيًا. لو المستودع في مسار مختلف، مرّر المسار:

```powershell
.\scripts\sync-release-to-existing-repo.ps1 -TargetRepo "C:\Path\To\Your\PayLinkRepo"
```

بعد النسخ راجع `git status`، وأنشئ Feature Branch وPull Request طبقًا لـ `docs/team-workflow.md`.
