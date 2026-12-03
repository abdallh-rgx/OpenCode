# مقارنة: PUBG Mobile 0.12.0 (UE 4.18) ↔ Fortnite 21.30 (UE 5.0) وخطة إعادة الهيكلة

الهدف: جعل أصول Erangel + Zombies من PUBG Mobile 0.12.0 تعمل داخل عميل Fortnite 21.30 Android عبر PAK يُحمَّل في `libUnreal.so`.

## 1) ما هو موجود في هذا المستودع

| المسار | المحتوى |
|---|---|
| `OGPGM/PUBG_MOBILE-0.12.0.apk` | عميل PUBG Mobile 0.12.0 (محرك UE 4.18.1، مكتبة `libUE4.so`) |
| `OGPGM/UnrealEngine-4.18.1-release/` | شفرة محرك UE 4.18.1 الكاملة (مرجع قراءة تنسيقات PUBG) |
| `Fortnite21.30/manifest-2130.bin` | مانيفست Epic الرسمي لبناء `++Fortnite+Release-21.30-CL-21088273-Android` |
| `Fortnite21.30/file-list.json` | قائمة كاملة: 10,917 ملفًا / 13.73GB |
| `Fortnite21.30/assembled/` | **100% محتوى المانيفست** مجمع ومتحقق منه sha1 (الكبيرة مقسومة `__partNNN`) |
| `Fortnite21.30/inventory.json` | فهرس كل ملف: الاسم، الحجم، sha1، مسارات التخزين |
| `Fortnite21.30/apk-inventory.json` | جرد APK 21.30 الحقيقي + التحقق الثابت |

## 2) الفروق الجوهرية بين التنسيقين

| المحور | PUBGM 0.12.0 (UE 4.18.1) | Fortnite 21.30 (UE 5.0.0) |
|---|---|---|
| التغليف | `.pak` تقليدي (FPakEntry،pak version 8) مع `.uasset` + `.uexp` + `.ubulk` منفصلة | IoStore: `.utoc` (فهرس) + `.ucas` (بيانات Zen) + `.pak` فقط لما لا يدعم IoStore |
| ترويسة الحزمة | `C1 83 5A 1E` (PackageFileSummary UE4) | Zen: `PackageObjectExport` بترتيب جديد، لا ترويسة UE4 |
| الخريطة | World Composition (tiles منفصلة `.umap` + TiledLayer) | World Partition + One File Per Actor (OFPA) |
| المسارات | `/Game/...` (PUBG namespace) | `/FortniteGame/Content/...` (يجب مطابقة mount point) |
| الشيدرات/المواد | Material UE4.18 (قوائم خصائص قديمة) | Material UE5.0 — لا يمكن نقل المشيّدات؛ تعيد بناء المواد |
| الشبكات | StaticMesh/SkeletalMesh UE4.18 | UE5 يقرأ UE4 meshes لكن الكوك يعيد بناء DDC (Nanite اختياري — الجوال معطّله غالبًا) |
| الصوت | `.ubulk` صوت UE4 | نفس المبدأ لكن الكوك UE5 يعيد التغليف |
| الأسماء المشفرة | PUBGM لا يشفّر الأسماء (NameIndex مباشر) | Fortnite مشفّر جزئيًا داخل الحزم الرسمية — لكن PAK المعدل بلا تشفير يعمل |

## 3) خطة إعادة الهيكلة (المسار العملي)

1. **فك أصول PUBG**: من `PUBG_MOBILE-0.12.0.apk` → فك `libUE4.so`-الاحتواء `.pak` (أداة `repak`/FModel/CUE4Parse مع إصدار pak 8 وAES فارغ) → استخراج Erangel tiles + Zombies assets (meshes/textures/sounds/blueprints-as-data).
2. **التحويل إلى صيغ وسيطة**: Meshes → `glTF`/`FBX`، Textures → `PNG/DDS` (ASTC للجوال)، الأصوات → `WAV/OGG`. (FModel يفعل ذلك مع تعريف mapping PUBG).
3. **إعادة البناء في مشروع UE 5.0.0** باسم `FortniteGame` ومسار `/FortniteGame/Content/Erangel/...` حتى يطابق mount point المتوقع.
4. **الخريطة**: تحويل tiles الـ World Composition إلى World Partition (أو تعطيل WP للحزمة واستخدام tiles كـ sub-levels — أخف للجوال).
5. **الطبخ على GitHub Actions**: `UnrealEditor-Cmd.exe FortniteGame -run=Cook -TargetPlatform=Android_ASTC -compressed` (يحتاج ثنائيات محرر UE 5.0 — تُستضاف في Release خاص أو صورة Docker).
6. **التغليف**: `UnrealPak` أو `IoStoreUtil` لملف `erangel-21.30-Android_ASTCClient.pak` + توليد `.sig` بحجم مطابق.
7. **الحقن والتحميل**: إدخال الـ PAK بجانب pakchunk اللعبة في APK المعاد حزمه، وMidnight يحقن `MountPak` عبر الإزاحات المُتحقق منها: `ProcessRequest=0x089F02F0`، `SetURL=0x089EDCF8` (كلاهما داخل مقطع `PT_LOAD` التنفيذي في `libUnreal.so` وتبدأ برولوج AArch64 صحيح — تم التحقق من الـ APK الحقيقي).

## 4) ما تم تأكيده من الـ APK الحقيقي (f9ffd4f0…sha256)

- مكتبة المحرك: **`libUnreal.so`** (228.9MB) — وليست `libUE4.so`؛ جرى إصلاح Midnight (`kUnrealLibrary`/`kCurlLibrary`).
- سلسلة البناء موجودة ASCII + UTF-16LE: `++Fortnite+Release-21.30-CL-21088273`.
- الإزاحتان صالحتان وظيفيًا في الملف الحقيقي.
- `assets/Cloud/BuildInfo.ini` + `cloudcontent.json` — نقطة تحميل المحتوى السحابي.

## 5) خطوات ملفات OpenCode القادمة

- عند اكتمال سير `fetch-content`: ستجد `Fortnite21.30/assembled/FortniteGame/Content/Paks/*.utoc|*.ucas` — هذه هي مرجع بنية IoStore الفعلية.
- المقارنة الميدانية القادمة: فك `pakchunk0-Android_ASTCClient.utoc` (أداة CUE4Parse) ومقارنة بنية Zen Package مع ترويسة UE4.18 من PUBGM.
