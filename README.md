# Notch (ناتچ‌بار نیتیو ویندوز)

**نسخه فعلی:** `v1.3.0`  
**مخزن رسمی:** https://github.com/Momares/notch

یک ابزار کاملاً نیتیو و سبک برای ویندوز (ساخته‌شده با **C# + WPF + Win32 API**) به شکل یک تک‌فایل اجرایی مستقل **`Notch.exe`** (حدود ۷۴۲ کیلوبایت با فونت‌های Embedشده Vazirmatn، بدون Electron، بدون WebView، بدون Node.js و بدون هیچ DLL جانبی).

## امکانات نسخه 1.3.0

### کنترل مدیا و صدا
- **کنترل هوشمند تمام مدیاهای در حال پخش (Windows SMTC + PotPlayer SDK):** نمایش کاور، عنوان، هنرمند، نوار زمان (Seek)، پخش/توقف، بعدی/قبلی و انتخاب خودکار اولویت‌دار ۵ سطحی (اولویت پخش‌کننده فعال در حال پخش روی پخش‌کننده Pause شده + امکان بازگشت از حالت دستی به Auto).
- **ویژوالایزر زنده ۲۴ باندی (WASAPI Loopback FFT):** تحلیلگر فرکانسی همگام با صدای سیستم با توقف واقعی پردازش صوت هنگام مکث یا حالت بیکار.
- **میکسر صدای سیستم و هر برنامه (Core Audio / WASAPI):** کنترل ولوم اصلی و هر برنامه به‌صورت مستقل، نوار پیک زنده و تنظیم مستقیم ولوم با اسکرول موس روی ناتچ بسته.

### ابزارهای حرفه‌ای (تب ابزارها / Tools)
- **File Drop (قفسه موقت فایل‌ها):** کشیدن فایل‌ها و پوشه‌ها روی ناتچ بسته یا باز، نمایش آیکون واقعی ویندوز (`SHGetFileInfo`)، حجم و نوع فایل، Drag کردن مجدد (تکی یا گروهی) به سایر برنامه‌ها، دابل‌کلیک برای باز کردن، نمایش در Explorer، تشخیص فایل‌های حذف یا جابه‌جا شده و نگهداری اختیاری پس از Restart. فقط از مسیر مرجع استفاده می‌شود و فایل‌های اصلی کاربر تغییر یا حذف نمی‌شوند.
- **Clipboard Manager (مدیریت کلیپ‌بورد):** ثبت رویدادمحور (`AddClipboardFormatListener` / `WM_CLIPBOARDUPDATE`) تاریخچه متن و تصویر با فعال‌سازی اختیاری کاربر (Opt-in)، جستجوی سریع، سنجاق کردن (Pin)، کپی مجدد با یک کلیک، ظرفیت قابل تنظیم (۲۰ / ۵۰ / ۱۰۰)، محدودیت مصرف حافظه تصاویر، احترام به Windows Clipboard Exclusion و فرمت‌های محرمانه رمزعبور، نگهداری پیش‌فرض در RAM، ذخیره دائمی اختیاری با رمزگذاری **Windows DPAPI** و عدم ثبت محتوای کلیپ‌بورد در لاگ یا شبکه.
- **Quick Launcher (لانچر سریع):** افزودن برنامه، فایل، پوشه یا Shortcut با Drag & Drop یا پنجره انتخاب، آیکون واقعی، جستجوی فارسی/انگلیسی با اجرا توسط `Enter`، چیدمان شبکه‌ای، مرتب‌سازی با Drag & Drop، تغییر نام و حذف بدون اسکن سنگین سیستم.

### Smart Notch 2.0 و بهره‌وری
- **سیستم اعلان‌های پویا (`NotificationService`):** صف اولویت‌دار با جلوگیری از تداخل و ادغام درجا برای تغییر ولوم، اتصال دستگاه صوتی، شارژر و هشدار باتری ضعیف، افزودن فایل به File Drop، کپی از Clipboard، پایان تایمر و وضعیت اختیاری Caps Lock / Num Lock؛ همراه با تنظیم مدت نمایش، کنترل هر نوع اعلان، حالت **Do Not Disturb (DND)** و سکوت کامل در حالت تمام‌صفحه.
- **زمان، تقویم شمسی/میلادی و کار و عادت (Tasks + Habits + Timeboxing):** تقویم شمسی بومی، تایمر پومودورو مبتنی بر زمان پایان UTC (بدون عقب‌افتادگی)، ادامه دقیق تایم‌باکس پس از مکث، پیگیری عادت‌های روزانه و نمایش هم‌زمان تایمر و موسیقی در حالت جمع‌شده.
- **مانیتور زنده سیستم و به‌روزرسانی GitHub:** نمودار لحظه‌ای CPU، RAM و شبکه، ذخیره امن تنظیمات با `.tmp`/`.bak` (`SafeStorage`) و بررسی غیرهم‌زمان انتشارهای جدید از مخزن رسمی `Momares/notch` همراه با تایید کاربر و بررسی سلامت فایل PE/SHA-256.

### طراحی و شخصی‌سازی
- ۴ تم قابل انتخاب (**Teal، Black، Glass، Light**) + رنگ تاکیدی دلخواه (Hex).
- ۳ اندازه (**کوچک، متوسط، بزرگ**) و ۳ سبک نمایش (**لبه بالا، مخفی ۶ پیکسلی، قرص شناور**).
- پشتیبانی کامل از زبان **فارسی (RTL)** و **انگلیسی (LTR)**، آیکون‌های برداری (`Path`)، چند مانیتور (اصلی، مانیتور فعال موس یا انتخابی)، شخصی‌سازی ترتیب و نمایش تب‌ها، ناوبری کیبورد (`Tab` / `Ctrl+Tab` / `Enter` / `Escape`) و رعایت تنظیمات Reduced Motion ویندوز.

## میانبرهای سراسری

| میانبر پیش‌فرض | عملکرد |
| --- | --- |
| `Alt + Space` (یا `Ctrl + Shift + N`) | باز و بسته کردن ناتچ |
| `Ctrl + Shift + V` (قابل تغییر / خاموش) | باز کردن مستقیم Clipboard Manager |
| `Alt + Q` (قابل تغییر / خاموش) | باز کردن مستقیم Quick Launcher |
| اسکرول موس روی ناتچ بسته | تنظیم دقیق ولوم سیستم |

## ساختار معماری پروژه

```text
NativeNotch/
  Program.cs                     نقطه ورود، Single-Instance و AppSettings
  Services/
    AppLogger.cs                 ثبت خطاهای throttled در %APPDATA%\NotchWindows\notch.log
    SafeStorage.cs               ذخیره اتمیک (.tmp + .bak) و بازیابی خودکار
    FullscreenService.cs         تشخیص هوشمند حالت تمام‌صفحه روی مانیتور هدف
    JalaliHelper.cs              تقویم شمسی و قالب‌بندی ارقام فارسی
    ShellIconHelper.cs           استخراج و کش آیکون واقعی ویندوز (SHGetFileInfo)
    NotificationService.cs       صف اولویت‌دار Smart Notch 2.0
    MediaService.cs              Windows SMTC + PotPlayer SDK + انتخاب ۵ سطحی
    AudioService.cs              Core Audio / WASAPI Master & Per-App Mixer
    SpectrumService.cs           WASAPI Loopback FFT با توقف واقعی در مکث
    SystemService.cs             آمار CPU، RAM، شبکه و باتری
    ProductivityService.cs       ذخیره‌سازی امن عادت‌ها و تسک‌ها
    FileDropService.cs           مدیریت مرجع فایل‌های قفسه File Drop
    ClipboardService.cs          WM_CLIPBOARDUPDATE + Privacy Filters + DPAPI
    LauncherService.cs           مدیریت میانبرها و اجرای سریع
    UpdateService.cs             بررسی GitHub Releases و تایید سلامت PE/SHA-256
  UI/
    UiFactory.cs                 تم‌ها، فونت Embedشده Vazirmatn، آیکون‌های برداری و کنترل‌های کیبوردپذیر
    NotchWindow.cs               هماهنگ‌کننده سبک پنجره، هات‌کی‌ها، Drag & Drop و Tray
    CompactNotchView.cs          حالت جمع‌شده، HUD نسبی ولوم و شمارنده File Shelf
    MediaTabView.cs              تب کنترل مدیا و انتخاب دستی/خودکار پخش‌کننده
    AudioTabView.cs              تب میکسر صدا
    TimeTabView.cs               تب ساعت، تقویم شمسی و تایمر
    TasksTabView.cs              تب کارها، عادت‌ها و تایم‌باکسینگ
    ToolsTabView.cs              تب یکپارچه ابزارها
    FileDropView.cs              رابط File Drop با Drag ورودی و خروجی
    ClipboardView.cs             رابط مدیریت کلیپ‌بورد
    LauncherView.cs              رابط لانچر سریع با مرتب‌سازی Drag & Drop
    SystemTabView.cs             مانیتور سیستم، شخصی‌سازی، اعلان‌ها و آپدیت GitHub
```

## اجرا و ساخت از سورس

- برای اجرا، کافی است فایل **`Notch.exe`** را اجرا کنید (فایل‌های تنظیمات در `%APPDATA%\NotchWindows` ذخیره می‌شوند).
- برای کامپایل تک‌فایلی بدون نیاز به Visual Studio یا SDK خارجی (با کامپایلر داخلی `.NET Framework 4.8` ویندوز):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
