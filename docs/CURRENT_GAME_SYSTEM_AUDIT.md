# Three Kingdoms 3D｜RiverPass 現有遊戲系統盤點

**目前可操作的是單機戰略地圖與建造原型。** 能選格、查看領土、興建四種城外建築、結算資源和架設浮橋。佔領計時及領土轉移有運算邏輯，但軍團事件仍須模擬。尚不能操作兩方軍團完成一場對戰。

本報告以本機 ThreeKingdoms3D 的 Unity 工程為準。路徑均相對於該工程根目錄，僅提交盤點文件，未將本機遊戲、工具或測試資料同步至此儲存庫。數值優先採用場景和資產實際序列化值，再核對程式。HEX 03 的提案與離線測試另列。

## 1. 系統完成度

|狀態|系統|可驗收界線|
|---|---|---|
|A 可運作|地圖、相機、選格、跨 Terrain 取樣、地形分類、領土顯示及計分|RiverPass 執行期間提供|
|A 可運作|城外建造、資源、占用、施工、修復、摧毀、重建|單一玩家的本局資料，含測試受擊|
|A 可運作|浮橋建造、外觀切換、修復及通行端點查詢|不含實際單位渡河|
|B 部分|佔領、軍寨駐防與視野、浮橋攻擊|有狀態或介面，缺正式軍團、戰鬥與視野消費端|
|B 部分|四陣營及玩家識別|一個本地操作方，未分離玩家帳戶與陣營|
|C 展示|兩座主城、軍營、三級城防、固定石橋、靜態守軍|有場景、美術或可切換子物件，未見對應完整玩法|
|D 未找到|武將、兵種、軍團移動與尋路、招募、戰鬥、補給、勝負、存檔、多人同步|沒有足以運作的正式系統|

## 2. 工程、場景與美術

- Unity 6000.7.1f1，Built-in Render Pipeline。依據為 ProjectSettings/ProjectVersion.txt、GraphicsSettings.asset、QualitySettings.asset 及 Packages/manifest.json。未指定 SRP，沒有 URP 依賴。
- EditorBuildSettings.asset 唯一啟用 Assets/ShanHe/Scenes/RiverPass.unity。BuildingShowcase 用來展示建築，_Recovery/0 為復原場景。另一個巢狀 Unity 教學專案使用 GetStarted_Scene，沒有併入正式 Assets。備份、快取與套件不計。
- 主工程 Assets 共有 24 支 C#（18 執行期、6 Editor）、3 個場景、17 個 Prefab、83 個材質、10 個 Shader、6 個 TerrainLayer、9 個 PNG、1 個字型。803 個 .asset 依主物件分為 763 Mesh、17 Texture2D、17 TerrainData、6 ScriptableObject 實例。後者是四種 BuildingData、PlacementProfile 和 PontoonSettings。
- RiverPass 引用 16 塊 TerrainData，中央用 Mountain1，另有 PhaseOne 八塊與 Phase2A 七塊。原中央 Generated/Terrain.asset 保留。世界 X −100～360、Z −100～300，合計 460×400 m。中央 320×270 m，高度範圍尺度 80 m，水位 3.7 m。既有量測為 513² 高度圖及 256² 混合圖。無 Terrain 樹木或細節原型，植被主要使用合併網格。
- Mountain1 既有紀錄顯示西北主峰調整區最高點 60.13→50.14 m、左側 47.77→42.42 m、右側 37.02→31.76 m。山麓混合區岩石權重減少 10.7%，補 23 處視覺植被。這些是既有製作紀錄，並非即時地形規則。
- StrategyCamera 初始焦點 (172,8,143)，距離 292，範圍 85～430，偏航 −21°、俯角 49°、俯角限制 28～72°、視角 43°。滑鼠滾輪縮放，拖曳或 WASD 平移，Q/E 每秒 45°，Home 重設，F 聚焦 A 城距離 150，G 切換格線。RiverPass 載入建造系統後焦點限制 X −85～340、Z −85～285。
- LandscapeLighting 增強與對照按鈕啟用。日照仰角 34°、方位 −48°、強度 1.25，陰影強度 0.95、偏差 0.018、法線偏差 0.12、陰影圖設定 4096。RiverReflection 使用 768×512、深度 24 的 RenderTexture，具 0.12 秒條件式更新限制。

## 3. 六角格、地形與領土

### 格網及選取

SliceSettings.HexCenter 使用尖頂軸向 Q、R，半徑 12 m。X = 12√3 × (Q + R/2)，Z = 18R。HexAt 以立方座標捨入修正，HexCorner 從 −30° 起每隔 60°。六鄰偏移為 (1,0)、(0,1)、(−1,1)、(−1,0)、(0,−1)、(1,−1)。距離取 |ΔQ|、|ΔR|、|ΔQ+ΔR| 的最大值。

MapInteraction.LateUpdate 處理光線選取，SelectedCell 提供選中格，TerritoryInfo 顯示狀態。TerritoryOverlay.DrawGrid 在本局替換靜態格線，Refresh、Fill、Border 產生陣營色及外框，Dispose 還原。固定格線與藍界不儲存所有權。

LocalTerritory 依 Terrain 聯集列舉候選。RiverPassTerrain.At 每格六扇區、每區 28 個樣點，按 Tile 取對應地形。缺地表即排除。新增範圍排除格心 Z>270、最高點>30 m 或 X<0 且 Z≥180 的背景地帶，保留中央原有完整格。HexSite 記錄中心、最高坡度、地形及保護旗標，預覽中心高度取最高點加 0.06 m。

|分類|旗標|實際判定|格數|
|---|---:|---|---:|
|平原|1|一般坡地 ≤10°|92|
|緩坡|2|>10° 且 ≤16°|77|
|丘陵|4|>16° 且 ≤29°|30|
|森林|8|非水域、非陡山且每格至少 2 棵|59|
|林緣|16|一般坡地至少 1 個相鄰森林樹量達標格，疊加旗標|107|
|河流|32|任一樣點高度 ≤3.7 m 或 Z 0～270 內符合 RiverX、RiverWidth 河帶|32|
|陡山|64|非河流且最高坡度 >29°|94|

原 203 格加 181 格，共 **384 格**。林緣不重複計總量。None=0 表示缺資料，blocked=96 禁止佔領河與陡山。540 筆樹格快照之外另有 ExpansionGroves 12 格，每格 5 株。位置為 (−3,0)、(−1,−3)、(2,−3)、(4,−2)、(−4,1)、(−3,−2)、(4,−4)、(6,−4)、(7,−2)、(−2,3)、(5,−3)、(0,−4)。美術樹木數不能直接代替這份分類資料。

### 所有權及佔領流程

- Local.asset 的 playerId=1。0 中立、1 魏、2 蜀、3 吳、4 第四陣營，依序為藍、綠、紅、紫。50 格由 territory 配給玩家 1，其他 334 格中立，四個 initialCells 均空。B 城存在不代表玩家 2 有土地。填色透明度 0.075，Score 每持有一格得 1 分，未接勝負。
- LocalTerritory.At、Owns、SetOwner 讀寫歸屬。TerritoryCell 保存 Coordinate、Terrain、Owner、Claimant、Progress、Paused，從共用 BuildingOccupancy 讀取建築及 HP，不複製第二份耐久。
- Report 按軍團 ID、陣營、格子、兵力、撤退和交戰更新。每支至少 500 人，中立空格立即取得。敵方空格累計 10 遊戲秒，0～100%，換主後清零。同陣營多軍不加速。交戰或多個進攻陣營競爭時暫停。Leave、轉格、撤退或低於門檻導致最後一支合格軍離開時清零。斷連不自動中立。
- 建築占用時不能佔領。Damage 摧毀後釋格，原歸屬保留，留在格內的合格軍下一次 Tick 才開始計時。固定主城、農舍與浮橋未使用一般占格 HP。Editor 的 ShanHe → Territory → Inspect occupation 可模擬事件，沒有自動派軍。

## 4. 主城、建築與經濟

### 主城與保護區

A 平台中心 X226、Z153，格 (7,8)。B 平台中心 X−6、Z8，格 (0,0)。兩座城由場景物件組成，未找到整城 Prefab。城牆、門樓、府衙、城內軍營與城防有美術，軍營及城防不列入城外選單。Barracks、CityDefense、Fortifications_L2 和 L3 各有兩筆場景引用。CityDefense 引用 Defense_L1～L3，兩個階段預設停用。未找到遊戲內升級費用、按鈕、效果數值、攻城血量或主城陷落判定。

PlacementProfile.reservedXZ 以矩形與格子相交保護 A 城 (193,121)～(259,181)、B 城 (−34,−25)～(29,41)、農舍 (272,84)～(284,94)、石橋 (131,98)～(175,106)。保護不等於有建築紀錄或指定領土。

### 城外四種與浮橋數值

來源為 Assets/ShanHe/Resources/Placement 下的 Local.asset、MilitaryCamp.asset、Granary.asset、Farmland.asset、LumberCamp.asset、Pontoon.asset。費用順序為金／木，時間單位為遊戲秒。

|類型與實際模型|允許地形|建造費|施工|HP|修復費|修復時間|效益|
|---|---|---:|---:|---:|---:|---:|---|
|軍寨 ForwardCamp|平原、丘陵|160/100|8|400|40/25|4|固定視野 45 m，駐軍減傷 25%|
|糧倉 Granary|平原、緩坡|120/80|6|300|30/20|3|額外糧容 300|
|田地 GoldenPaddy|平原、緩坡|60/40|4|180|15/10|2|每秒糧食 3|
|林場 LumberCamp|森林、林緣|80/40|5|200|20/10|2.5|每秒木材 2|
|浮橋 三狀態|見第 5 節|0/180|15|2000|0/40|5|每次回復 500|

軍寨及田地的原版 Prefab 仍在，實際指向 HexVariants。allowed 依表前四列為 5、3、3、24。林緣可兼容基底坡地用途。地理上 220 格有至少一種選擇，軍寨 96、糧倉及田地各 140、林場 142，不可相加。選址統計已排保護區，未要求土地、資源及本局占用。

### 操作、生命週期與資源

1. BuildingPlacement.Choose、Pointer、Confirm 透過選單、滑鼠吸附及獨立預覽材質顯示綠／紅與原因。預覽停用碰撞。左鍵確認前再驗證，右鍵或 Esc 取消，R 每次旋轉 60°。R 每次 60°，左鍵確認、右鍵或 Esc 取消。BuildingView 按內切圓限制比例，PlacementGround.Fit 依足跡取高、加 0.025 m 並貼地收邊。
2. BuildingManager.Validate 核對資料、旋轉 0～5、己有領土、單格占用、浮橋引道、保護區、地形與支付能力。無道路前置。Build 重新驗證後整筆付款。BuildingRecord 含唯一 ID、前身 ID、資料 ID、擁有人、位置、朝向、生命、狀態、時間、駐軍及生產儲存值。BuildingOccupancy.At 查存活，ById 可查歷史。
3. 施工與重建以滿 HP 起始，未完工不生效但可受擊。完工受損不自癒。Repair 要求受損且仍持有土地，扣款後計時，完成回滿。修復中再受擊會中斷。傷害按減傷後向上取整且至少 1。HP 歸零清駐軍、釋格、停止功能。重建驗證原 ID、擁有者、位置及類型，再付建造費並建立新 ID。
4. 測試 UI 提供受擊 60、摧毀、修復、重建、駐軍或撤出。SetGarrison 只記錄字串，Vision、Defense、InSight 可查詢，沒有正式軍隊驗證或戰爭迷霧。
5. ResourceStock 開局金 2000、木 1000、糧 80、基本糧容 150。MapInteraction.LateUpdate 傳入 Time.deltaTime，BuildingManager.Tick 在工作完成點切分時間，每座按產率乘有效秒數獨立結算。受損或修復中的已完工建築仍運作。先存主城，再逐倉存放，滿倉部分不能入帳。糧倉毀損至零時只移除該倉容量與存糧。
6. 四種 softLimit 和 increasePerExtra 均為 0。啟用時超出門檻的每一座增加設定比例的基價，金木各自向上取整。未見金木容量上限、週期金收入、招募價格、軍糧消耗、補兵或行軍結算。缺少規則不代表價格為零。

## 5. 河流、石橋與浮橋

- 河面中心約 (140.34,3.70,135)，石橋橋面中心 (152.65,11.95,102)，長約 46 m。RiverReflection 提供水面倒影。現有石橋為場景資產，未見正式軍團導航邊。
- PontoonPlacement.Point、Sync 與 LocalPontoons.SuggestedBank、StartReason、Preview、Build 走特殊建造入口。己方起點、可登陸、緊鄰水域、無建築、上限 1 座。對岸無己有要求，不自動取得土地。
- 六方向每 0.5 m 採樣，跨度 ≤65 m，僅單段河道，須跨至另一岸並至少留 2 m 乾地。落點坡度 ≤26°，橋中心和左右 2.3 m 檢查，兩岸高度較高值另加 1.5 m 作引道門檻。距保護區 <3.9 m、其他未毀橋 <7.8 m、建築中心 <12 m 均排除。Inside 仍限制中央 X (4,316)、Z (4,266)，沒有向全地圖開放。
- 施工中採中央留缺口的模型，完工與摧毀各自切換。完成才 Passable，Crossings 雙向列出端點，Opened、Removed 可供訂閱。既有測例 (5,7) 方向 3 能架橋，整格陡山禁佔與岸點坡度判定分開。
- LocalPontoons.Attack 需要 IBridgeCombat.TryResolve 回傳陣營、攻擊來源、遠近程、射程、可見、視線與傷害。距離扣除橋半寬 2.3 m，近戰另限 4 m，傷害倍率 1。無 Combat 提供者時不能正式攻擊。測試 Hit 每次最大 HP 的 25% 即 500。施工可受擊，耐久歸零取消計時、撤銷通行，毀後須重造。

## 6. 軍團、武將與多人

|需求|本機證據及限制|
|---|---|
|軍團、兵力、撤退|LocalTerritory.Presence 接受 ID、格子、兵力、陣營及交戰／撤退旗標。未見軍團生成、移動命令、兵力損耗、撤退路線或軍團上限|
|模型與動畫|Generated 有靜態守軍、頭盔及長矛 Mesh。未找到主工程獨立可操控軍團 Prefab 或軍團動畫控制器|
|戰鬥|已有受擊、減傷及橋梁攻擊介面。未見選敵、自動戰鬥、通用攻擊距離、兵種克制、士氣及補兵|
|武將、部隊與陣營|未見固定武將名冊、武將能力值、兵種綁定、軍團加成、隨機分配陣營或軍營招募|
|網路及對局|未見 Colyseus 接入、權威指令、同步、正式對局存檔、積分門檻或勝負流程。可序列化紀錄不等於已有持久化|

## 7. 地理公平性及離線分析

本機 Documentation/Hex03 的分析結果不會在啟動遊戲時自動載入。下表為半徑內包含中心的格數。共同樣本只保留兩城同方向同相對格位都存在的位置。地理可建與現行己有可建分列。

|半徑|A/B 有效格|A/B 可建|A/B 現有土地可建|共同樣本每側|共同 A/B 可建|
|---|---|---|---|---:|---|
|3|37/37|19/18|19/0|37|19/18|
|5|91/82|53/55|31/0|82|47/55|
|7|160/122|91/73|31/0|113|63/72|

- A 原 50 格可建 31，軍寨 8、糧倉與田地各 18、林場 22。B 的 50 格提案可建 31，軍寨 11、糧倉與田地各 18、林場 31。兩套名單不重疊。**B 提案未寫入正式初始資料。**
- balance.py 的 A* 測試按進入地形計算。平原 1、緩坡 1.25、森林 1.6、丘陵 2、陡山 6、河流禁止、橋 3。森林採位元遮罩，林緣單獨不覆蓋坡地成本。一般通行口徑 258 格排除陡山及水，與高成本爬坡測試不同。
- 模擬原橋 (3,6) ↔ (6,6) 時，A/B 到東口 4.60/15.90，到中央 (3,5) 9.20/11.65，兩方互攻 20.25/19.90。南側 (5,1) ↔ (8,1) 固定渡口及雙岸通道均只是假設情境。遊戲沒有套用這些成本或新渡口。

## 8. 程式架構、驗證與風險

以下路徑以 Assets/ShanHe 為基準，檔名對應主要類別。

|路徑|主要職責及依賴|
|---|---|
|Scripts/MapInteraction.cs、StrategyCamera.cs|Awake 只在 RiverPass 載入 Placement/Local，建立 BuildingPlacement，協調選取、相機和 OnGUI|
|Scripts/SliceSettings.cs、GrassSurfaceMath.cs|格心、轉換、河道與程序化地表計算|
|Scripts/LandscapeLighting.cs、RiverReflection.cs|光影對照、水面鏡射|
|Scripts/Placement/PlacementProfile.cs、BuildingData.cs、PontoonSettings.cs|6 份 ScriptableObject 實例的三種資料型別|
|Scripts/Placement/RiverPassTerrain.cs、LocalTerritory.cs、TerritoryOverlay.cs|地形與領土介面、格子狀態、事件、動態疆界|
|Scripts/Placement/BuildingPlacement.cs、BuildingManager.cs|單局系統組裝、放置輸入、共用 BuildingOccupancy 與 ResourceStock|
|Scripts/Placement/BuildingView.cs、PlacementGround.cs|預覽、模型、地基和跨區高度。跨縫貼圖仍取中心地塊|
|Scripts/Placement/LocalPontoons.cs、PontoonPlacement.cs|共享領土與庫存，另管橋紀錄、攻擊介面及端點|
|Editor/SampleSceneBuilder.cs、Geometry.cs、GrassAndLightingUpgrade.cs|範例建圖、幾何生成、草地陰影升級及截圖，不等於手工修改後的場景重建工具|
|Editor/PlacementSetup.cs、PlacementTests.cs、TerritoryInspection.cs|樹格快照更新、放置回歸、佔領事件模擬|

### 驗證邊界

- 既有本機 HEX 03 隔離紀錄為 384 格、66 項放置測試通過。HEX 02 曾驗證 350 組邊區放置，HEX 03 離線測試記錄 3,072 組路徑交叉核對。這些是先前測試，並非本次重跑。
- 本次讀取原始碼、資產、場景序列化內容與本機日誌。現有 Logs/Editor.log 含成功編譯記錄，未見 error CS 或 Shader error。未啟動 Unity，不能保證即時 Console、所有平台建置、所有子資產引用、特定 GPU 顯示或效能。
- 尚不能從程式確定 B 玩家登入後的陣營歸屬、正式可通行成本、實際跨橋碰撞、平衡目標及勝負條件。無證據證明遠端其他分支或未提供的伺服器具備這些功能。

### 優先風險及建議順序

1. 先確認開局領地和玩家身分，分開玩家、陣營與資源帳戶。否則 B 雖有場景主城，仍不能按現行規則從己有格建造。
2. 明確地表取樣、林地快照與可通行格的共同規則。優先複用 IHexTerrain、IHexTerritory、IBridgeLinks，測試南端繞行、岸坡與斷橋重算。
3. 建立真正的軍團事件來源後接 Report、Leave、駐軍及 IBridgeCombat。驗證領土計時與建築釋格，勿把 Editor 設定所有權當成權威命令。
4. 補足主城狀態、招募、補給及勝負規格，再規劃同步和持久化。測試按鈕與直接扣血須與正式操作隔離。

## 附錄　場景、建築、地形、材質與 Shader 路徑

星號表示 RiverPass 場景 YAML 直接出現該資產 GUID。無星號仍可能由 Prefab、材質、設定檔或 Resources 間接載入，亦可能為舊版保留資產。

~~~text
  Assets/_Recovery/0.unity
  Assets/ShanHe/Art/Buildings/CityDefense/Stages/Defense_L1.prefab
  Assets/ShanHe/Art/Buildings/CityDefense/Stages/Defense_L2.prefab
  Assets/ShanHe/Art/Buildings/CityDefense/Stages/Defense_L3.prefab
  Assets/ShanHe/Art/Buildings/Farmland/Farmland.prefab
  Assets/ShanHe/Art/Buildings/Granary/Granary.prefab
  Assets/ShanHe/Art/Buildings/HexVariants/ForwardCamp.prefab
  Assets/ShanHe/Art/Buildings/HexVariants/GoldenPaddy.prefab
  Assets/ShanHe/Art/Buildings/HexVariants/Olive.mat
  Assets/ShanHe/Art/Buildings/HexVariants/Rice gold.mat
  Assets/ShanHe/Art/Buildings/HexVariants/Rice light.mat
  Assets/ShanHe/Art/Buildings/HexVariants/Straw.mat
  Assets/ShanHe/Art/Buildings/LumberCamp/LumberCamp.prefab
  Assets/ShanHe/Art/Buildings/MilitaryCamp/MilitaryCamp.prefab
  Assets/ShanHe/Art/Buildings/PontoonBridge/PontoonBridge_Complete.prefab
  Assets/ShanHe/Art/Buildings/PontoonBridge/PontoonBridge_Construction.prefab
  Assets/ShanHe/Art/Buildings/PontoonBridge/PontoonBridge_Destroyed.prefab
  Assets/ShanHe/Art/Buildings/Shared/Architecture.shader
  Assets/ShanHe/Art/Buildings/Shared/Ash.mat
  Assets/ShanHe/Art/Buildings/Shared/Blue.mat
  Assets/ShanHe/Art/Buildings/Shared/Brass.mat
  Assets/ShanHe/Art/Buildings/Shared/Canvas.mat
  Assets/ShanHe/Art/Buildings/Shared/Cap.mat
  Assets/ShanHe/Art/Buildings/Shared/Cedar.mat
  Assets/ShanHe/Art/Buildings/Shared/Clay.mat
  Assets/ShanHe/Art/Buildings/Shared/Dirt.mat
  Assets/ShanHe/Art/Buildings/Shared/End.mat
  Assets/ShanHe/Art/Buildings/Shared/Grain.mat
  Assets/ShanHe/Art/Buildings/Shared/Harvest.mat
  Assets/ShanHe/Art/Buildings/Shared/Honey.mat
  Assets/ShanHe/Art/Buildings/Shared/Ink.mat
  Assets/ShanHe/Art/Buildings/Shared/Iron.mat
  Assets/ShanHe/Art/Buildings/Shared/Joint.mat
  Assets/ShanHe/Art/Buildings/Shared/Log.mat
  Assets/ShanHe/Art/Buildings/Shared/Meadow.mat
  Assets/ShanHe/Art/Buildings/Shared/Oak.mat
  Assets/ShanHe/Art/Buildings/Shared/Pale.mat
  Assets/ShanHe/Art/Buildings/Shared/Plaster.mat
  Assets/ShanHe/Art/Buildings/Shared/Red.mat
  Assets/ShanHe/Art/Buildings/Shared/Reed.mat
  Assets/ShanHe/Art/Buildings/Shared/Ridge.mat
  Assets/ShanHe/Art/Buildings/Shared/Rope.mat
  Assets/ShanHe/Art/Buildings/Shared/Silk.mat
  Assets/ShanHe/Art/Buildings/Shared/Soil.mat
  Assets/ShanHe/Art/Buildings/Shared/Stone.mat
  Assets/ShanHe/Art/Buildings/Shared/Tile.mat
  Assets/ShanHe/Art/Buildings/Shared/Walnut.mat
  Assets/ShanHe/Art/Buildings/Shared/Water.mat
  Assets/ShanHe/Generated/FarmDetail/Channels.mat
  Assets/ShanHe/Generated/FarmDetail/Earthen bunds.mat
  Assets/ShanHe/Generated/FarmDetail/Farm tracks.mat
  Assets/ShanHe/Generated/FarmDetail/Field margins.mat
  Assets/ShanHe/Generated/FarmDetail/Footboards.mat
  Assets/ShanHe/Generated/FarmDetail/Furrows.mat
  Assets/ShanHe/Generated/FarmDetail/Grain canopy.mat
  Assets/ShanHe/Generated/FarmDetail/Rice and grain.mat
  Assets/ShanHe/Generated/FarmDetail/Sluice frame.mat
  Assets/ShanHe/Generated/Foliage 0.mat
  Assets/ShanHe/Generated/Foliage 1.mat
  Assets/ShanHe/Generated/Foliage 2.mat
  Assets/ShanHe/Generated/Foliage 3.mat
  Assets/ShanHe/Generated/Terrain.asset
  Assets/ShanHe/Generated/Tilled soil.mat
  Assets/ShanHe/Generated/Young crops.mat
  Assets/ShanHe/Resources/Placement/ExpansionGroves.prefab
  Assets/ShanHe/Resources/Placement/PlacementGround.shader
  Assets/ShanHe/Scenes/BuildingShowcase.unity
  Assets/ShanHe/Scenes/RiverPass.unity
  Assets/ShanHe/Shaders/CoursedStone.shader
  Assets/ShanHe/Shaders/GrassDetail.shader
  Assets/ShanHe/Shaders/Grid.shader
  Assets/ShanHe/Shaders/Irrigation.shader
  Assets/ShanHe/Shaders/LeafSpray.shader
  Assets/ShanHe/Shaders/PanAndCoverTiles.shader
  Assets/ShanHe/Shaders/RiceCanopy.shader
  Assets/ShanHe/Shaders/River.shader
* Assets/ShanHe/Art/Buildings/Barracks/Barracks.prefab
* Assets/ShanHe/Art/Buildings/CityDefense/CityDefense.prefab
* Assets/ShanHe/Art/Buildings/CityDefense/Stages/Fortifications_L2.prefab
* Assets/ShanHe/Art/Buildings/CityDefense/Stages/Fortifications_L3.prefab
* Assets/ShanHe/Generated/Blue territorial boundary.mat
* Assets/ShanHe/Generated/BridgeDetail/Ashlar 0.mat
* Assets/ShanHe/Generated/BridgeDetail/Ashlar 1.mat
* Assets/ShanHe/Generated/BridgeDetail/Ashlar 2.mat
* Assets/ShanHe/Generated/BridgeDetail/Ashlar 3.mat
* Assets/ShanHe/Generated/BridgeDetail/Ashlar 4.mat
* Assets/ShanHe/Generated/CityDetail/Battlement masonry.mat
* Assets/ShanHe/Generated/CityDetail/Burnished bronze.mat
* Assets/ShanHe/Generated/CityDetail/Cinnabar beams.mat
* Assets/ShanHe/Generated/CityDetail/Coping stone.mat
* Assets/ShanHe/Generated/CityDetail/Eave discs.mat
* Assets/ShanHe/Generated/CityDetail/Gate straps.mat
* Assets/ShanHe/Generated/CityDetail/Glazed tile courses.mat
* Assets/ShanHe/Generated/CityDetail/Lattice backing.mat
* Assets/ShanHe/Generated/CityDetail/Ridge pottery.mat
* Assets/ShanHe/Generated/CityDetail/Rosewood.mat
* Assets/ShanHe/Generated/Cliff outcrops.mat
* Assets/ShanHe/Generated/Dark foundation.mat
* Assets/ShanHe/Generated/Dark timber.mat
* Assets/ShanHe/Generated/Dry grass layer.terrainlayer
* Assets/ShanHe/Generated/Garrison coats.mat
* Assets/ShanHe/Generated/GrassV2/Dry grass detail.terrainlayer
* Assets/ShanHe/Generated/GrassV2/Grass material.mat
* Assets/ShanHe/Generated/GrassV2/Meadow detail.terrainlayer
* Assets/ShanHe/Generated/Grey green ceramic roof.mat
* Assets/ShanHe/Generated/Hex grid.mat
* Assets/ShanHe/Generated/Meadow layer.terrainlayer
* Assets/ShanHe/Generated/Mountain rock layer.terrainlayer
* Assets/ShanHe/Generated/Mountain1/Terrain.asset
* Assets/ShanHe/Generated/Phase2A/Terrain_South1.asset
* Assets/ShanHe/Generated/Phase2A/Terrain_South2.asset
* Assets/ShanHe/Generated/Phase2A/Terrain_South3.asset
* Assets/ShanHe/Generated/Phase2A/Terrain_SW.asset
* Assets/ShanHe/Generated/Phase2A/Terrain_West1.asset
* Assets/ShanHe/Generated/Phase2A/Terrain_West2.asset
* Assets/ShanHe/Generated/Phase2A/Terrain_West3.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_E.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_N.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_NE.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_NW.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_S.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_SE.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_SW.asset
* Assets/ShanHe/Generated/PhaseOne/Terrain_W.asset
* Assets/ShanHe/Generated/River silt layer.terrainlayer
* Assets/ShanHe/Generated/River water.mat
* Assets/ShanHe/Generated/Roof ridges.mat
* Assets/ShanHe/Generated/Selected hex.mat
* Assets/ShanHe/Generated/Terrain material.mat
* Assets/ShanHe/Generated/TreeDetail/Leaves 0.mat
* Assets/ShanHe/Generated/TreeDetail/Leaves 1.mat
* Assets/ShanHe/Generated/TreeDetail/Leaves 2.mat
* Assets/ShanHe/Generated/TreeDetail/Leaves 3.mat
* Assets/ShanHe/Generated/Warm plaster.mat
* Assets/ShanHe/Generated/Weathered stone.mat
* Assets/ShanHe/Generated/Worn earth road.mat
~~~
