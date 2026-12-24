# IDLE FARM EMPIRE — REVIEW INDEX

حزمة مراجعة كود من نسخة Unity الحالية، دون تعديل أنظمة اللعبة أو حذف ملفات. المسارات داخل الحزمة تحفظ بنية المشروع الأصلية. ملفات `.meta` مرفقة للحفاظ على GUID عند الفحص.

## نطاق الحزمة

- كل ملفات C# تحت `Assets`: **14 ملفًا**.
- لا توجد ملفات `.inputactions` في المشروع.
- المشهد الوحيد: `Assets/Scenes/Main.unity`.
- Prefabs اللاعب/الكاميرا: لا يوجد Prefab لاعب أو كاميرا؛ الكاميرا تُنشأ/تُهيأ برمجيًا في `FarmGame`.
- Prefabs التفاعل والحيوانات والمباني المرتبطة: Chicken, Cow, ChickenCoop, CowBarn, Farmhouse, StorageSilo.
- إعدادات: `Packages/manifest.json`, `ProjectSettings/InputManager.asset`, `ProjectSettings/ProjectSettings.asset`, `EditorBuildSettings.asset`, `ProjectVersion.txt`, `TagManager.asset`.
- Unity: `6000.3.31f1`. لا توجد حزمة `com.unity.inputsystem` في manifest، و`activeInputHandler: 0` أي Legacy Input Manager.

## ملفات C# ووظائفها

| المسار | الوظيفة |
|---|---|
| `Assets/Scripts/Runtime/FarmGame.cs` | نقطة التشغيل Runtime: إنشاء الكاميرا والعالم والمباني والحقول والحيوانات والواجهة، الإدخال واللمس، اختيار العناصر، التنقل بين الأراضي، `Selectable`, `AnimalWander` |
| `Assets/Scripts/Runtime/WorldBuilder.cs` | بناء التضاريس والعالم 3000×3000، النهر/البحيرة/الطرق/الغابات/الصخور/الجسر، LOD والتوزيع والمواد |
| `Assets/Scripts/Runtime/Localization.cs` | العربية RTL/الإنجليزية وتشكيل النص العربي |
| `Assets/Scripts/Core/FarmCore.cs` | منطق اللعبة النقي: الحالة، الاقتصاد، الدجاج/الأبقار، البيض/الحليب، المحاصيل، الجمع/البيع، الترقيات، الأراضي، Offline |
| `Assets/Scripts/Core/SaveSystem.cs` | حفظ JSON ذري مع Checksum ونسخة احتياطية |
| `Assets/Scripts/Core/TrialStoreConfig.cs` | بوابة Trial Free Store وحماية Production |
| `Assets/Scripts/Core/AssemblyInfo.cs` | معلومات التجميع وصداقة الاختبارات |
| `Assets/Editor/FarmBuild.cs` | إنشاء المشهد وبناء Android ومسار Trial |
| `Assets/Editor/MintImport.cs` | استيراد نماذج Mint وبناء Prefabs وLOD |
| `Assets/Editor/NaturalMaterials.cs` | توليد مواد طبيعية ومياه وتضاريس |
| `Assets/Editor/WorldMaterials.cs` | مواد Grass005 والأوراق والجذوع |
| `Assets/Tests/EditMode/FarmEngineTests.cs` | اختبارات منطق الاقتصاد والحيوانات والإنتاج والحفظ والمتجر |
| `Assets/Tests/PlayMode/FarmPlayModeTests.cs` | اختبارات تشغيل وصور PlayMode والكاميرا والواجهة والأراضي |
| `Assets/ThirdParty/NVJobWater/NVWaterShaders.cs` | مكوّن مياه طرف ثالث قديم؛ مواد الماء الحالية لا تعتمد عليه كمسار أساسي |

## المشهد وPrefabs

| المسار | الوظيفة |
|---|---|
| `Assets/Scenes/Main.unity` | مشهد واحد فيه GameObject باسم `FarmGame` ومكوّن `FarmGame` فقط؛ بقية العالم والكاميرا والواجهة تُبنى برمجيًا |
| `Assets/Resources/FarmVisuals/Chicken.prefab` | نموذج دجاجة ثابت مع LODGroup وBoxCollider وMeshRenderers؛ لا Animator/Rigidbody/NavMeshAgent |
| `Assets/Resources/FarmVisuals/Cow.prefab` | نموذج بقرة ثابت مع LODGroup وBoxCollider وMeshRenderers؛ لا Animator/Rigidbody/NavMeshAgent |
| `Assets/Resources/FarmVisuals/ChickenCoop.prefab` | حظيرة دجاج بصرية |
| `Assets/Resources/FarmVisuals/CowBarn.prefab` | حظيرة أبقار بصرية |
| `Assets/Resources/FarmVisuals/Farmhouse.prefab` | بيت المزرعة البصري |
| `Assets/Resources/FarmVisuals/StorageSilo.prefab` | صومعة التخزين البصرية |

## الكاميرا والتحكم

- كاميرا Perspective علوية مائلة بزاوية **52°**، تُهيأ في `FarmGame.SetupCamera/ApplyCamera`.
- الهدف `camTarget` والمسافة `camDistance` بين **28 و520م**؛ حدود الهدف ±1380م لمنع كشف حد العالم.
- لمسة واحدة: Pan. لمستان: Pinch Zoom حقيقي بتغيير مسافة الكاميرا.
- فأرة: سحب للـPan وعجلة للـZoom، لبيئة Editor/سطح المكتب.
- لا دوران حر للكاميرا ولا متابعة شخصية.
- تنقل الأراضي: اختيار قطعة من العالم أو الخريطة المصغرة، سابق/التالي، وانتقال سلس `flying` نحو هدف الكاميرا.
- الإدخال Legacy: `Input.GetTouch`, `Input.GetMouseButton`, `Input.mousePosition`, `Input.mouseScrollDelta`. لا Input Actions.

## هل توجد شخصية مزارع قابلة للحركة؟

**لا.** لا توجد شخصية مزارع، ولا Player Controller، ولا CharacterController، ولا NavMeshAgent للاعب، ولا Prefab لاعب. اللعب الحالي إدارة من كاميرا علوية وواجهة لمس.

## التفاعل مع عناصر المزرعة

- ضغط/نقر خارج الواجهة يطلق `Physics.Raycast` من الكاميرا.
- العناصر القابلة للاختيار تحمل مكوّن `Selectable` ومعرّفًا نصيًا.
- الحقول: عرض الحالة والمحصول ونسبة النمو والجاهزية؛ الزراعة والحصاد من المتجر/الواجهة.
- حظيرة الدجاج: عدد الدجاج والسعة والبيض المنتظر.
- حظيرة الأبقار: عدد الأبقار والسعة والحليب المنتظر.
- الصومعة: سعة المخزن والمستخدم.
- قطع الأراضي: اختيار، معلومات، شراء، انتقال كاميرا، سابق/التالي وخريطة مصغرة.
- أزرار الواجهة: المتجر، جمع، المخزن، ترقية، الأرض، تبديل اللغة.
- لا تفاعل مباشر مع حيوان فردي، ولا إطعام/حلب/جمع بيض بالضغط على الحيوان.

## الدجاج والأبقار

- الحالة عددية في `FarmState`: `Chickens` و`Cows`، لا كائنات بيانات فردية لكل حيوان.
- البداية: دجاجتان وبقرة.
- الشراء من المتجر؛ السعة مرتبطة بمستوى الحظيرة في الوضع التجاري، وTrial يلغي السعر وقيود الشراء.
- العرض: نسخ Prefab بعدد الحيوانات، إعادة بناء العرض عند تغير العدد.
- الحركة: `AnimalWander` يختار هدفًا عشوائيًا داخل نصف قطر حول موطن ثابت، يتحرك بسرعة 0.8م/ث، يدور بسلاسة، مع Bob عمودي بسيط.
- لا Rig/Animator، لا مشي بالأرجل، لا أكل/شرب/نوم، لا تجنب تصادم أو NavMesh.

## الإنتاج والتغذية والتكاثر والسلوك

- إنتاج البيض: **6/ساعة لكل دجاجة**.
- إنتاج الحليب: **3/ساعة لكل بقرة**.
- `FarmEngine.Tick` يجمع كسور الإنتاج ويحوّلها لوحدات صحيحة في `PendingEggs/PendingMilk`.
- سعة الانتظار مرتبطة بسعة المخزن؛ الفائض يُسجل في `LostToFullStorage`.
- Offline Production يحسب الزمن المنقضي بسقف 12 ساعة ويمنع مكافأة رجوع الساعة للخلف.
- الجمع ينقل المنتظر للمخزن، والبيع من واجهة المخزن.
- **التغذية: غير موجودة.** لا علف أو جوع أو عطش أو صحة.
- **التكاثر: غير موجود.** زيادة العدد بالشراء فقط.
- **السلوك:** Wander + Bob + Turn فقط؛ لا حالات AI أو قطيع أو تفاعل اجتماعي.

## مكتمل / ناقص / غير مؤكد

### مكتمل في الكود الحالي
- كاميرا علوية Pan/Pinch Zoom وحدود عالم.
- اختيار Raycast للعناصر والأراضي.
- شراء دجاج/أبقار وسعات حظائر وترقيات.
- إنتاج بيض/حليب وجمع وبيع وتخزين وOffline.
- عرض حيوانات ثابتة النموذج مع Wander/Bob.
- حفظ واستعادة الحالة العددية.

### ناقص صراحة
- شخصية مزارع قابلة للحركة.
- Input System الحديث وInput Actions.
- تغذية وجوع وعطش وصحة.
- تكاثر وأعمار ومراحل نمو حيوان.
- Rig/Animation للحيوانات.
- سلوك قطيع/NavMesh/تجنب تصادم/أكل/شرب/نوم.
- تفاعل فردي مع الحيوان.

### غير مؤكد من هذه الحزمة وحدها
- أداء Android الحقيقي وFPS/RAM/حرارة؛ الحزمة كود وإعدادات فقط.
- جودة النماذج والخامات النهائية؛ ملفات FBX والخامات الكاملة ليست داخل حزمة المراجعة.
- أي أنظمة خارج `Assets` أو خدمات خارجية؛ لم يظهر في الكود المستخرج اعتماد Gameplay عليها.

## تعليمات الوصول

- الفرع المطلوب: `review/gameplay-animal-audit`
- مجلد الحزمة: `review-package/`
- ابدأ من `review-package/REVIEW_INDEX.md` ثم `Assets/Scripts/Runtime/FarmGame.cs` و`Assets/Scripts/Core/FarmCore.cs`.
- لا دمج في `main` من هذه الحزمة؛ هي للمراجعة فقط.
