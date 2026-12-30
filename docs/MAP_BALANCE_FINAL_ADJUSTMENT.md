# RiverPass 全地圖公平性實際調整

**判定：可進入本機地圖、建築及橋梁人工驗收。尚不能判定正式軍團對戰平衡。** 已將 28 份通過隔離驗證的檔案套回 ThreeKingdoms3D。正式檔與驗收檔逐份 SHA-256 相同。未修改或推送 GitHub。

## 1　開局與本次決策

以 [第一輪](MAP_BALANCE_ANALYSIS.md)、[V2](MAP_BALANCE_VALIDATION_V2.md)、[V3](MAP_BALANCE_VALIDATION_V3.md) 為基準。修改前正式 A 50 格、B 0 格。V2 四格方案是比較基線，其中 B 原有的 50 格只存在於提案。實際採用 A 的最小調整，B 在該案之上再交換一對，未採用 A 的 (8,4) → (11,8)。

|項目|四格提案 A／B|本機驗收 A／B|判定|
|---|---|---|---|
|領土及六鄰連通|50／50|50／50|通過，無重疊|
|可建築位置聯集|31／31|31／31|通過|
|田地|18／18|18／18|通過|
|糧倉|18／18|18／18|通過|
|林場|22／31|22／22|通過|
|軍寨|8／11|8／8|通過|
|開局土地排除河流及陡山|48／50|48／50|仍差 2 格|

在 Unity 用兩隊各自的 playerId、共用正式領土、原始資源和四份 BuildingData 呼叫 BuildingManager.Validate。候選可重疊。原本地形上 A 兩格陡山 (5,7)、(6,12) 仍計所有權，不計可建或佔領。B 自由操作及 AI 未新增。

![領土](MapBalanceFinal/Territory.png)

## 2　正式地圖調整與座標

- A 把北橋東口 (6,6) 還給中立，補入 (10,9)。B 由 Hex03 草案退 (4,0)、補 (-2,-3)，再退 (3,-2)、補 (-1,-3)。四橋口均中立且禁建。B 最接近南西岸仍有三格，A 距北東岸只有一格。
- 移動 38 株原有樹木，樹幹和樹冠一起移動，保留各自原格。清出 B 東門至兩個西橋頭、A 南側集結及東橋頭通道。保留 Mountain1 原檔並改用新網格副本。
- 調動 5 群共 25 株擴張林地。(-1,-3) → (-3,-1)、(4,-4) → (4,-3)、(0,-4) → (3,-3)、(-2,3) → (10,-3)、(4,-2) → (12,-3)。後兩處是南部中立林地。保留 540 株基準樹及 60 株擴張樹的總數，調整森林判定使用的群落座標。
- 北橋 (3,6) ↔ (6,6) 在 Z=102 原軸線加寬至原來的 2.1 倍，石橋面約 11.76 m，調整兩岸橋台並對齊拱面、欄杆與斜坡。未移石橋中心。南橋 (5,1) ↔ (8,1)，沿 Z=18，X 約 114.32 至 176.67，另有兩端各 4.2 m 接坡。新增木棧橋、支柱、欄杆、連續可站立面。搬開兩塊穿入南橋的岸石，將水面末端延至 Z=−13，使其收進既有低窪河床。原水位、河道公式和 Terrain 不變。
- 固定橋資料存於 Local.asset，經 LocalPontoons.Crossings 提供雙向連線。固定橋不計入玩家浮橋額度。保護框阻止橋面建築及浮橋重疊。未修改任何經濟、兵種、戰鬥、城防、佔領秒數或勝負公式。


**A 起始 Q,R**　(9,3) (10,3) (11,3) (8,4) (9,4) (10,4) (11,4) (7,5) (8,5) (9,5) (10,5) (11,5) (7,6) (8,6) (9,6) (10,6) (11,6) (5,7) (6,7) (7,7) (8,7) (9,7) (10,7) (5,8) (6,8) (7,8) (8,8) (9,8) (10,8) (4,9) (5,9) (6,9) (7,9) (8,9) (9,9) (10,9) (4,10) (5,10) (6,10) (7,10) (8,10) (9,10) (4,11) (5,11) (6,11) (7,11) (8,11) (4,12) (5,12) (6,12)

**B 起始 Q,R**　(0,-4) (1,-4) (2,-4) (3,-4) (4,-4) (-2,-3) (-1,-3) (0,-3) (1,-3) (2,-3) (3,-3) (4,-3) (-2,-2) (-1,-2) (0,-2) (1,-2) (2,-2) (-3,-1) (-2,-1) (-1,-1) (0,-1) (1,-1) (2,-1) (3,-1) (4,-1) (-3,0) (-2,0) (-1,0) (0,0) (1,0) (2,0) (3,0) (-4,1) (-3,1) (-2,1) (-1,1) (0,1) (1,1) (2,1) (-3,2) (-2,2) (-1,2) (0,2) (1,2) (-4,3) (-3,3) (-2,3) (-1,3) (0,3) (-3,4)

**新增禁建標記**　(6,0) (7,0) (8,0) (5,1) (6,1) (7,1) (8,1) (5,2) (6,2) (7,2) (6,6)

**地形類型或林緣旗標改變**　(-1,-4) (0,-4) (1,-4) (4,-4) (10,-4) (11,-4) (12,-4) (13,-4) (-1,-3) (0,-3) (3,-3) (4,-3) (9,-3) (10,-3) (11,-3) (12,-3) (13,-3) (-1,-2) (4,-2) (9,-2) (10,-2) (11,-2) (12,-2) (-3,-1) (3,-1) (4,-1) (-2,2) (-1,2) (-2,3) (-3,4)

逐筆見 [全域座標及前後旗標](MapBalanceFinal/FullArea.csv)、[原林 38 株](MapBalanceFinal/Trees.csv)、[擴張林地 25 株](MapBalanceFinal/Groves.csv)。不以改動地形門檻或成本來湊數。

![地形比較](MapBalanceFinal/Terrain.png)

## 3　完整 Terrain、外圍與繞行

16 份 [Terrain 座標](MapBalanceFinal/TerrainTiles.csv) 覆蓋 X −100…360、Z −100…300，共 460 × 400 m。調整前後各採 184,000 個 1 m 方格中心，全部有 Terrain，地表高度及坡度輸出相同，16 份 TerrainData 雜湊未變。A 城中心 (226,153) 至西／東／南／北界分別為 326／134／253／147 m，B 城 (−6,8) 為 94／366／108／292 m。扣除平台後 A 最近東界 103 m，B 最近西界 66.5 m、南界 75.5 m。B 西南退路較短。

以每格六扇區 168 個含邊界樣本檢查完整性，另以每公尺對應 Q,R 核對。共相交 552 個座標，441 完整、111 邊界殘格。本輪沒有增加格數。384 格之外的 168 個座標全部列在 CSV。空白格的所有者欄留空，與正式中立 0 不同。

|範圍|數量|通行、佔領與建造|
|---|---:|---|
|正式陸地非保護|216|可佔、至少一種建築候選，須控地，另受實際障礙限制|
|正式陸地保護|42|地形允許佔領、禁止建造，包含主城核心，不能推定軍團可穿越|
|陡山／河流|94／32|禁佔禁建，路線測試排除，跨河走橋邊|
|格外完整陡坡|48|背景、不可佔建，部分緩坡碎片仍納入地面測試|
|格外完整緩地|9|地形可能可行，未開放佔建|
|邊界殘格|111|只測地表可行部分，禁止越出 Terrain，不賦予所有權|

格外投影 40,342 m²，其中水位以上且坡度 ≤25° 共 28,782 m²。距低地、陡坡及外界至少約 5 m 的點佔 17,081 m²。這些可通行但不可佔建的地表候選包含裝飾背景，非已接入的軍團導航。西北 (-7,10)、(-8,11)、(-7,11)、(-8,12)、(-9,14)、(-10,16) 與東北 (8,16) 無可直接接入的既有緩地。北方 (0,16)、(1,16) 可接現有陸地但只增強北側擴張，故保留背景，將資源調整集中至原有南部中立帶。

以 1 m 八鄰網格、直行 1 對角 √2、5 m 淨空限制做無橋地表對照，不含樹、兵、建築。兩門外站位全域最短 297.4 m，最低到 Z 約 −25.5 m，其中格外路徑點 0。限制只走既有格投影仍為 297.4 m，排除 Z < 0 則不連通。因此南端原本就能陸繞，並非必須走橋。格外無更短通道的結論只適用這組起終點及地形模型。

![外圍](MapBalanceFinal/Perimeter.png)

## 4　攻城、集結、回防與擴張

沿用 V3 模擬尺寸，盾槍弓騎寬深高分別 8×5×2、8×6×2、7×5×2、10×7×3 m，5×5 地表取樣，最大坡 25°、高差 3 m。對 1,064 條相鄰邊每種編隊測 12 站，橋面與接坡作承載面，不算牆。納入 540 株原林和 60 株擴張林樹根，另驗橋面。未納入所有無碰撞裝飾、動態轉向與排隊。以城牆和城門幾何距離一至三個格距分攻城、支援、集結，至少兩條攻擊線先命中牆或門為候選。攻方還須控制鄰地，正式攻城控制器仍缺。

|守方|盾兵接敵候選|兩軍分流|三軍分流|五軍分流|盾兵集結候選|
|---|---|---:|---:|---:|---:|
|A|(7,6) (8,6) (9,6) (5,8) (4,9)|5|3|3|11|
|B|(0,-2) (1,-2) (-2,0) (2,0) (-3,1) (1,1) (-2,3) (-1,3)|8|6|5|20|

V3 的五軍分流位置 A 0、B 4。本輪 A 3、B 5。A 已有分流選擇，B 仍較易被展開進攻。兩輪障礙涵蓋不同，V3 未包含擴張林 60 株。以盾、弓、槍、騎、第二弓分別自集結帶進場，不共格，單路最多 5 邊，每目標最多取 24 條。以下各列為不同軍團。

**A 城 外五軍分流樣本**

- 盾　(8,4) → (7,5) → (7,6)

- 弓　(7,4) → (6,5)

- 槍　(9,4) → (8,5) → (8,6)

- 騎　(11,4) → (10,5) → (9,6)

- 弓　(10,4) → (9,5)

**B 城 外五軍分流樣本**

- 盾　(-1,-4) → (-1,-3) → (-1,-2) → (-2,-1) → (-2,0)

- 弓　(-5,2) → (-4,2)

- 槍　(-5,4) → (-4,4) → (-3,3) → (-3,2) → (-3,1)

- 騎　(0,-4) → (0,-3) → (0,-2)

- 弓　(-2,-3) → (-2,-2)

排除 18 個城內核心後的 240 個陸地格在普通六鄰圖為單一連通區。加上固定盾兵寬度後，最大區 179 格、次區 14 格、47 格無有效格心出邊。**未通過全地圖固定寬度無死角**。部分樹林可容許局部偏移，但此處未放寬規則。詳見 [逐邊結果](MapBalanceFinal/Edges.csv)，+ 通過，C 非地形碰撞，T 樹，S 坡度或高差，W 水，O 地形外。

### 路線試算

使用 Hex03 成本，以 Dijkstra 同時最小化移動與控地等待，未封閉南部陸繞。平原 1、緩坡 1.25、森林 1.6、丘陵 2，橋 3／3.75。每點 3 秒為假設，橋邊只驗連線與靜態支撐，未實作速度。以 A (8,6)、B (1,1) 為門外起點。進攻含控地、中立按設計 3 秒、敵空地 10 秒。另列本機中立即時。回防假定路已控制。非軍團實機秒數。

|出發|試驗|行軍成本 × 3 + 等待 = 秒及路線|
|---|---|---|
|A|雙橋至敵城外|15.05 × 3 + 38 = 83.15 s　(8,6) → (8,5) → (8,4) → (8,3) → (8,2) → (8,1) → (5,1) → (4,1) → (3,1) → (2,1) → (1,1)|
|A|本機中立即時|15.05 × 3 + 20 = 65.15 s　(8,6) → (8,5) → (8,4) → (8,3) → (8,2) → (8,1) → (5,1) → (4,1) → (3,1) → (2,1) → (1,1)|
|A|禁走兩橋|20.25 × 3 + 53 = 113.75 s　(8,6) → (8,5) → (8,4) → (8,3) → (8,2) → (8,1) → (8,0) → (8,-1) → (8,-2) → (8,-3) → (7,-3) → (6,-2) → (5,-2) → (4,-2) → (3,-1) → (2,0)|
|A|北口回防|3.25 × 3 + 0 = 9.75 s　(6,6) → (7,6) → (8,6)|
|A|南口回防|5.5 × 3 + 0 = 16.5 s　(8,1) → (8,2) → (8,3) → (8,4) → (8,5) → (8,6)|
|B|雙橋至敵城外|15.65 × 3 + 31 = 77.95 s　(1,1) → (1,2) → (2,2) → (2,3) → (3,3) → (3,4) → (3,5) → (3,6) → (6,6) → (7,6)|
|B|本機中立即時|15.65 × 3 + 10 = 56.95 s　(1,1) → (1,2) → (2,2) → (2,3) → (3,3) → (3,4) → (3,5) → (3,6) → (6,6) → (7,6)|
|B|禁走兩橋|21.35 × 3 + 66 = 130.05 s　(1,1) → (2,1) → (3,1) → (4,0) → (5,-1) → (6,-2) → (7,-3) → (8,-3) → (8,-2) → (8,-1) → (8,0) → (8,1) → (8,2) → (8,3) → (8,4) → (8,5) → (8,6)|
|B|北口回防|11.0 × 3 + 0 = 33.0 s　(3,6) → (3,5) → (3,4) → (3,3) → (2,3) → (2,2) → (1,2) → (1,1)|
|B|南口回防|6.05 × 3 + 0 = 18.15 s　(5,1) → (4,1) → (3,1) → (2,1) → (1,1)|

V3 西岸兩條整隊回防皆斷，本輪四種隊寬均有路。北線仍差 23.25 秒，改善的是可達性，未消除地理差。雙橋設計計時 A 慢 5.20 秒，本機中立即時則慢 8.20 秒。若兩方都由 1,500 滿員盾兵無干擾攻擊一級城，沿用 1,000 ÷ (8 × 0.8) = 156.25 秒，設計計時含行軍為 A 239.40／B 234.20 秒。交戰、離位、駐軍與修復會使此估算失效。

|目的地|A 地理／整隊秒|B 地理／整隊秒|
|---|---|---|
|中央(3,5)|33.6／33.6|43.2／43.2|
|西側(-6,5)|144.55／204.55|42.15／74.55|
|東側(14,5)|30.3／30.3|108.0／110.7|
|南側(8,-3)|56.25／56.25|43.05／49.05|
|中立林間(11,-3)|48.0／48.0|59.55／66.9|
|北側(1,15)|58.35／無路|146.25／無路|

主城格距 4／5／7 內，扣除核心、已屬任一方及保護格後，中立可建 A 6／21／58、B 9／24／41。近程 B 略多，遠程 A 多 17 格。北方有地形可達但整隊不能接入的選址，保留為後續機動性測試。

![行軍擴張](MapBalanceFinal/Movement.png)

## 5　實景驗收

Unity 同一垂直鏡位，中心 XZ (130,100)，正交半高 201 m，2300 × 2000。兩次都關閉霧作俯視檢查，未將鏡位或霧設定存回。前圖為原場景展示邊界，後圖啟用正式執行時格網及領土覆蓋，格線和色塊差異不代表 Terrain 變形。

### 調整前
![調整前](MapBalanceFinal/Before.png)

### 調整後
![調整後](MapBalanceFinal/After.png)

### 主城、雙橋與南橋細節
![中央](MapBalanceFinal/Central.png)
![南橋](MapBalanceFinal/SouthBridge.png)

## 6　工程驗收及復原

- 備份在 `Backups/Balance_20261230_165045/`，含 Assets、Packages、ProjectSettings、before.txt 及 after.txt。前 1,981 份，後 2,002 份。修改 7 個既有檔，新增 21 個含 meta，不刪檔。還原時關閉 Unity，依 Changes.csv 將 7 個舊檔從備份複製回同路徑，僅移除本次新增的 BalanceFinal 資料夾與其 meta。不要還原其他工作或刪除原 Mountain1。
- Unity 6000.7.1f1 隔離驗證，掃描 1,340 個 Transform、16 個 Terrain 及場景依賴，無偵測到遺失的 Script、Prefab 實例、場景依賴或啟用中 MeshRenderer 材質錯誤。無編譯或 Shader 錯誤。首輪切換 Play 時 UnityEditor.Search.SearchDatabase 發生一次索引越界，獨立重跑沒有重現。兩輪 PlacementTests 均 66 項通過。見 [Play Mode](MapBalanceFinal/PlacementTests.txt)、[橋與建造](MapBalanceFinal/UnityMapCheck.txt)。
- 修正首輪南橋射線按錯誤名稱篩選、兩端高度落差及岸石穿模。末輪每橋跨 10 m 寬、21 條線各 301 點均命中，北橋端點最大地面高差約 0.245 m，南橋約 0.040 m。仍須以正式軍團驗證上橋轉彎、動態碰撞與大量通行。固定橋經 Crossings 查詢，沒有新增軍團行軍程式或重寫浮橋生命週期。
- 仍未達成北橋回防時間接近、固定編隊全域可走、雙方遠端擴張機會等量。建議下一步先用現有版本驗收兩橋與主城出入口，勿直接把本輪秒數當成對戰勝率。

### 全部遊戲內容差異

詳見 [變更及雜湊](MapBalanceFinal/Changes.csv)。三份程式限於地圖固定橋配置、查詢及林地座標。其他檔案如下。

- 新增 `Assets/ShanHe/Generated/BalanceFinal.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Branches SW.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Branches SW.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Cliff outcrops.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Cliff outcrops.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 0.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 0.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 1.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 1.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 2 SW.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 2 SW.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 3 SW.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Leaves 3 SW.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Mesh 001 Meandering river.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Mesh 001 Meandering river.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/SouthBridge.prefab`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/SouthBridge.prefab.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Timber.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Timber.asset.meta`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Walk.asset`
- 新增 `Assets/ShanHe/Generated/BalanceFinal/Walk.asset.meta`
- 修改 `Assets/ShanHe/Resources/Placement/ExpansionGrovesBranches SW.asset`
- 修改 `Assets/ShanHe/Resources/Placement/ExpansionGrovesLeaves 2 SW.asset`
- 修改 `Assets/ShanHe/Resources/Placement/Local.asset`
- 修改 `Assets/ShanHe/Scenes/RiverPass.unity`
- 修改 `Assets/ShanHe/Scripts/Placement/LocalPontoons.cs`
- 修改 `Assets/ShanHe/Scripts/Placement/PlacementProfile.cs`
- 修改 `Assets/ShanHe/Scripts/Placement/RiverPassTerrain.cs`

### 報告及附檔


- `docs/MapBalanceFinal/After.png`
- `docs/MapBalanceFinal/Before.png`
- `docs/MapBalanceFinal/Central.png`
- `docs/MapBalanceFinal/Changes.csv`
- `docs/MapBalanceFinal/Edges.csv`
- `docs/MapBalanceFinal/FullArea.csv`
- `docs/MapBalanceFinal/Groves.csv`
- `docs/MapBalanceFinal/Movement.png`
- `docs/MapBalanceFinal/Perimeter.png`
- `docs/MapBalanceFinal/PlacementTests.txt`
- `docs/MapBalanceFinal/SouthBridge.png`
- `docs/MapBalanceFinal/Terrain.png`
- `docs/MapBalanceFinal/TerrainTiles.csv`
- `docs/MapBalanceFinal/Territory.png`
- `docs/MapBalanceFinal/Trees.csv`
- `docs/MapBalanceFinal/UnityMapCheck.txt`
- `docs/MAP_BALANCE_FINAL_ADJUSTMENT.md`
