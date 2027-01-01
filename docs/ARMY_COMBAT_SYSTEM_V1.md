# Phase 5｜軍團自動戰鬥系統 V1.0

## 基線與操作

已核對 GitHub main 79af99e47b5bc69a9060cd552697dea16c00f027 的 PROJECT_ROADMAP、ARMY_MOVEMENT_COMBAT_AND_FORMATION_V1、GENERAL_UNIT_SYSTEM_V1、ECONOMY_SYSTEM_V1 及 Phase 1 至 4 實作文件。沿用每將固定兵種、每人五軍、每軍 5,000 人上限、藍紅陣營與代理隊形。設計文件第 7 節的每秒一次是測試起點。以下係數、距離、損失換算及方向修正均為本次可調測試值，尚未定版。

開啟 RiverPass，依原流程選兩邊的武將。左鍵選取、Ctrl 多選或框選，右鍵移動到敵軍附近的合法土地。每個軍團自動選目標。原尋路仍限制己方及中立土地，不能點入敵軍所在格。對手在原地自行交戰，沒有自動行軍或追擊。戰場標籤顯示交戰、現有兵力與該輪損失，右側顯示軍名、武將、兵種、目前與上限、狀態、目標與損失。消滅時上方短暫提示。選取與陣形仍由原 UI 管理。

## 接敵與資料流

1. ArmyControl.Pointer 沿用既有行軍更新，然後以遊戲時間驅動 Session 內的 CombatManager。戰鬥邏輯經 Arena 取得現時世界位置與視線，透過 ArmyManager 驗證變更。沒有新增軍團資料庫。
2. 每個結算點取雙方現役快照。排除同玩家、同勢力、已消滅及超距目標，撤退軍團不攻擊。盾兵與弓兵優先最近合法威脅，槍兵優先騎兵，騎兵優先弓兵和撤退軍團。每輪重查，未命中合法目標則結束攻擊。ArmyState.Supporting 追加在原列舉末端，保留原序號，僅提供狀態接口，沒有攔截或戰術決策。
3. ArmyState.Fighting 表示交戰。交戰者保留 Phase 3 路徑、進度與終點，暫停行軍並朝敵人轉向，展開所選戰陣，橋上保留縮列。單純受遠射而無法反擊的部隊可繼續移動。離戰還原原狀態，下一步仍由原尋路驗證。手動停止或取消優先，未授權中途任意改寫命令。
4. 視線使用兩軍中心上方 2.4 公尺間的 Physics.Linecast，另以最長一公尺間距檢查地形高度、主城平台和建築占用。近戰額外阻擋無格土地、河床、陡山，橋面以實際橋梁射線檢查。遠程可越過未遮擋的水面。未實作戰爭迷霧。
5. 同一時間先決定每軍至多一擊，再按目標合併扣兵，允許同時戰敗。冷卻按攻擊者保存，改目標不重置。CombatManager.Log 保留最近 1,024 筆開始、攻擊、損失、消滅和結束事件，帶 tick、軍團 ID、有效損失與射擊旗標。場景重載保留同局計時、目標和紀錄，跨程式保存完整交戰不在本期。
6. ApplyLoss 經原 Change 驗證單一兵種。零兵時沿用 Disbanded 歷史與 eliminated 武將名單，區別一般解散。軍團 ID 保留，該將本局無法重新部署，名額釋放。清除命令、選取、編組、隊形、箭矢和實體。已消滅的軍團不再參與下一輪。

## 四兵種與損失

數值集中在 Assets/ShanHe/Scripts/Army/CombatManager.cs 的 CombatRules。每局可透過 ArmyControl.Combat.rules 於開戰前設定，採用正值，間隔按結算時點向上取整。

|兵種|攻擊|防禦|水平射程 m|間隔 s|
|---|---:|---:|---:|---:|
|盾|0.92|0.60|22|1|
|槍|1.10|0.42|22|1|
|弓|1.24|0.22|48|2|
|騎|1.18|0.38|22|1|

- 攻擊能力等於現有兵力乘攻擊係數與兵種修正。槍對騎乘 1.4，弓兵在 22 公尺內改為近戰乘 0.45。沒有武將個人加成。
- 防禦抵銷等於目標現有兵力乘防禦係數及方向係數。用軍團資料的朝向和兩軍實際位置的水平單位向量點積判斷。正面 ≥ 0.5 乘 1，側面乘 0.85，背面 < −0.5 乘 0.7。
- 傷害取攻擊能力扣抵銷後與 40 的較大值，再乘傷害倍率 1。除以 20 向下取整換算戰損，最少 1，單擊最多目標當前兵力的 18% 向上取整。多軍合計不超過存活數。低兵力與長時間對戰仍需平衡審查。

## Unity 測試與數值記錄

以 Unity 6000.7.1f1 隔離副本編譯。使用 Unity Test Framework 及編輯器批次 ArmyPlayTests.Run。保留原 Phase 1 至 4 檢查。各組 PASS 為腳本斷言數，EditMode 按測試案例計。矩陣由一個案例執行，未重複計入。

|測試|結果|
|---|---|
|[EditMode](ArmyCombatV1/EditMode.xml)|21/21，既有 15 及 CombatTests 6 項|
|[選取、生成、重載](ArmyCombatV1/ArmyPlay.txt)|33/33|
|[移動與尋路](ArmyCombatV1/Movement.txt)|58/58|
|[隊形](ArmyCombatV1/Formation.txt)|28/28|
|[建築與經濟](ArmyCombatV1/PlacementPlay.txt)|66/66|
|[戰鬥 Play Mode](ArmyCombatV1/Combat.txt)|21/21|

### 兵種對戰

[完整 48 場 CSV](ArmyCombatV1/Duels.csv) 記錄 16 種有序配對，兵力分別為 1,500 對 1,500、2,100 對 1,200、75 對 110。以下為等兵力結果。固定相距 20 公尺、雙方正面、無遮擋、不移動，弓兵處於受壓近戰。這組測試驗證正式結算器，不含 AI、主動拉距或地形偏好。遠距弓箭、地形遮蔽、側向與背向修正須分開解讀。

|A|B|A 初始|B 初始|勝方|遊戲秒|A 損失|B 損失|
|---|---|---:|---:|---|---:|---:|---:|
| ShieldInfantry | ShieldInfantry | 1500 | 1500 | draw | 234 | 1500 | 1500 |
| ShieldInfantry | SpearInfantry | 1500 | 1500 | draw | 168 | 1500 | 1500 |
| ShieldInfantry | Archer | 1500 | 1500 | A | 44 | 44 | 1500 |
| ShieldInfantry | Cavalry | 1500 | 1500 | B | 61 | 1500 | 821 |
| SpearInfantry | ShieldInfantry | 1500 | 1500 | draw | 168 | 1500 | 1500 |
| SpearInfantry | SpearInfantry | 1500 | 1500 | draw | 133 | 1500 | 1500 |
| SpearInfantry | Archer | 1500 | 1500 | A | 41 | 55 | 1500 |
| SpearInfantry | Cavalry | 1500 | 1500 | A | 39 | 502 | 1500 |
| Archer | ShieldInfantry | 1500 | 1500 | B | 44 | 1500 | 44 |
| Archer | SpearInfantry | 1500 | 1500 | B | 41 | 1500 | 55 |
| Archer | Archer | 1500 | 1500 | draw | 449 | 1500 | 1500 |
| Archer | Cavalry | 1500 | 1500 | B | 39 | 1500 | 61 |
| Cavalry | ShieldInfantry | 1500 | 1500 | A | 61 | 821 | 1500 |
| Cavalry | SpearInfantry | 1500 | 1500 | B | 39 | 1500 | 502 |
| Cavalry | Archer | 1500 | 1500 | A | 39 | 61 | 1500 |
| Cavalry | Cavalry | 1500 | 1500 | draw | 117 | 1500 | 1500 |

### 平衡觀察

在此距離，槍兵對騎兵 39 秒勝出，損失 502 人。騎兵對盾兵 61 秒勝出，損失 821 人。盾兵對槍兵 168 秒同歸於盡。弓兵對其餘三種近戰皆敗，近戰弓對弓長達 449 秒。原因包括受壓係數、兩秒攻擊間隔及最低傷害。這些結果顯示近身壓制與槍克騎生效，也顯示同兵種低輸出殘局偏長。沒有依單次矩陣擅改正式數值。遠射另以 36 公尺的間隔測試與 RiverPass 雙弓對射驗證，不將近戰矩陣用作遠程勝率。

### RiverPass 與效能

從原部署格 (8,6) 下令前往 (2,2)，以 0.1 秒步進正式移動與戰鬥執行器，在第 32 遊戲秒進入交戰。這是指定兵種與路線的單次接敵時間。Play Mode 使用原場景的格網、實際 Terrain、橋梁和建築占用介面，於記憶體部署測試軍團。重播以手動遊戲秒進行，量測幀率時改用正常 Update。測試將目標位置透過 ArmyManager 移出射程，另測我方沿 Phase 3 路線接敵、停止與恢復。建築遮蔽使用臨時占用記錄。以下為原始結果。

~~~text
PASS original spawn march (8, 6) toward (2, 2) in 32s
PASS bridgehead (3, 6) (3, 6) (3, 5)
PASS bridgehead (5, 1) (5, 1) (4, 2)
PASS city perimeter (5, 8) (4, 9)
PASS forest (-4, 1) (-3, 1)
PASS plain (8, 1) (9, 1)
PASS terrain occlusion ((-4, 5), (-2, 5))
PASS building occlusion (6, 4)
PASS visible arrow and target HUD ((7, 3), (6, 5))
PASS moving target leaves range
PASS dead target, arrow and rank cleanup
PASS march before contact
PASS fight preserves paused edge
PASS resume after contact
PASS player stop respected
PASS opposing archers simultaneous shots
PASS ten distinct legal sites
PASS multiple deaths and release 6
PASS retargeting
STRESS ticks 300 attacks 636 searches 1643
PASS five vs five simultaneous
FRONT (6, 5) (6, 6) (7, 3) (7, 4) (8, 0) vs (7, 5) (7, 6) (8, 3) (8, 4) (9, 0)
FPS 135.26 frames 365 seconds 2.699 armies 10 figures 152 updates 365 meanMs 0.1628 peakMs 12.3836 ticks 4 interval 1 searches 40 attacks 32 managedBytes 16908288 allocatedBytes 519261730 objects 1693
PASS reload ten engagements
~~~

效能數字為批次編輯器代理模型樣本，包含場景內其他物件。meanMs 與 peakMs 包括結算、同步與戰鬥效果，不含一般行軍或完整渲染。記憶體與物件是取樣時的全場總量。STRESS 為獨立加速連續交戰。短樣本的單幀峰值明顯高於平均，結算輪包含物理查詢與場景同步，正式模型需另外量測。FPS 取自重新部署後的十軍交戰，首輪在計時前觸發，ticks 包含首輪。這些數據不代表正式美術或發行版效能。

## 模型與後續接口

沿用 Phase 4 Resources/ArmyUnits 下的四兵種替換約定。近戰前探、受擊位移與閃色、死亡隱藏後清除。Resources/ArmyUnits/Projectile.prefab 可替換程式生成的箭矢，正 Z 軸朝前。箭矢是已結算射擊的短暫顯示，無獨立碰撞傷害或延遲扣兵。目標消失即清除顯示。ArmyControl.CombatCue 提供攻擊、受擊及消滅等通知供 Animator 銜接，動畫不可反向重算傷害。

未下載、購買或提交外部素材。待補正式四兵種攻擊、受擊、死亡、弓兵拉弓放箭、馬與騎手同步、箭矢和特效。尚未以正式模型或人工操作驗收視覺。Phase 6 可使用 Combat.Target、Engaged、Log 和 CombatCue，未實作指令 AI、攔截、追擊、士氣補給、攻城或勝負。

## 預計提交清單

- 修改 `Assets/ShanHe/Scripts/Army/ArmyData.cs`
- 修改 `Assets/ShanHe/Scripts/Army/ArmyManager.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyControl.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyHud.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyMovement.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyRanks.cs`
- 修改 `Assets/ShanHe/Editor/ArmyPlayTests.cs`
- 新增 `Assets/ShanHe/Scripts/Army/CombatManager.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyBattle.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyCombatChecks.cs`
- 新增 `Assets/ShanHe/Tests/Editor/CombatTests.cs`
- 新增 `Assets/ShanHe/Scripts/Army/CombatManager.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyBattle.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyCombatChecks.cs.meta`
- 新增 `Assets/ShanHe/Tests/Editor/CombatTests.cs.meta`
- 修改 `docs/PROJECT_ROADMAP.md`
- 新增 `docs/ARMY_COMBAT_SYSTEM_V1.md`
- 新增 `docs/ArmyCombatV1/EditMode.xml`
- 新增 `docs/ArmyCombatV1/ArmyPlay.txt`
- 新增 `docs/ArmyCombatV1/PlacementPlay.txt`
- 新增 `docs/ArmyCombatV1/Movement.txt`
- 新增 `docs/ArmyCombatV1/Formation.txt`
- 新增 `docs/ArmyCombatV1/Combat.txt`
- 新增 `docs/ArmyCombatV1/Duels.csv`

僅本機。備份 Backups/ArmyPhase5 含 before.json、after.json、原始來源與 phase5.patch。比對 Assets、Packages、ProjectSettings、docs。未刪除檔案，場景、TerrainData、橋、主城、領土、經濟與名單維持原雜湊。回復前關閉 Unity 並比對 after.json，僅還原上述修改檔、移出本階段新增檔，保留其後的使用者變更。
