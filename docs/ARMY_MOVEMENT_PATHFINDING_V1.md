# Phase 3｜軍團移動與六角格 A* V1.0

基準 [898bb62](https://github.com/dennischu0116-boop/threekingdom/commit/898bb62c226c84bcf22419dd2bccdf6510f74798)，Unity 6000.7.1f1，Built-in。測試對象為正式 RiverPass 的隔離副本。沿用本機專案，遠端仍僅為分階段程式與文件，沒有上傳完整地圖工程。

## 原有系統與接入

核對 PROJECT_ROADMAP、ARMY_CORE_IMPLEMENTATION_V1、ARMY_SPAWNING_AND_CONTROL_V1、ARMY_MOVEMENT_COMBAT_AND_FORMATION_V1 §4 以及 RIVERPASS_FINAL_BALANCE_REPORT。維持 ArmyData、ArmyManager、MapInteraction、StrategyCamera 及舊版 Unity Input。沿用 Territory.Cells、RiverPassTerrain、SliceSettings.HexAt/HexCenter 和六個 Adjacent 軸向位移。從 16 塊 Terrain 的現行資料取得 387 格。沒有重新產生格網或調整領土。沿用代理模型，不需新增美術。

進入 RiverPass，照原流程為雙方選五將。左鍵、Ctrl、拖框選取 A 方，右鍵短按地面下令，拖曳旋轉。行軍中可改令，面板可停止、繼續、取消、定位與解散。Esc 取消並清除選取。接受命令後以線條標示規劃路線，青色目標標記顯示各軍分配格。無效目標顯示訊息，格網內以紅色叉號標示。舊命令在新指令驗證失敗時保留。

## 搜尋和成本

HexPathfinder 快取既有節點鄰接，使用 SortedSet 優先佇列，重用搜尋字典、前驅、成本與佇列，忽略過期項。一般邊進入目的格時收費。軸向距離為 (|dq|+|dr|+|dq+dr|)/2。一般邊成本至少 1，橋邊至少覆蓋端點間的軸向距離，因此啟發值不高估。測試以相同圖、零啟發作對照。未找到路徑時回傳無限成本和空路徑。

| 地形或連線 | 測試成本 |
|---|---:|
| 平原 | 1 |
| 緩坡 | 1.25 |
| 森林（含疊加林緣） | 1.6 |
| 丘陵 | 2 |
| 陡山、河流 | 禁行 |
| 北橋 | 3 |
| 南橋 | 3.75 |

MarchRules 集中校準值，每成本單位暫用 3 秒。兵種沒有速度差。依最終地圖報告沿用分橋成本與陡山禁行。早期設計中的陡山 6、一般橋 3 屬分析參考。純林緣保留底層地形成本。以上不是已核准的正式速度。己方與中立格可通行，不允許穿越敵方領土。鄰敵攻佔留給後續領土與攻城整合，未自動奪地。

## 雙橋、障礙與通行

Local.asset 的 fixedCrossings 提供橋頭。建造保留區同時涵蓋橋頭，行軍改檢查主城和建築實際保留範圍、即時建築占用、地形及通行連線。北橋格心 Z=108 偏離實際 Z=102，改由保留帶中心與橋面 MeshCollider 採樣，橋頭顯示點仍映回原格。南橋中心 Z=18。兩橋沿線逐段取樣，過水時不進河床格。一般邊檢查沿線地面高度與固定建築。兩橋都封閉時測試兩岸間無路。既有浮橋只接受 Passable，完工事件新增連線，失效時不再擴展。浮橋實際通行與拆毀中斷未納入雙固定橋驗收。

- PROFILE (3, 6) (6, 6) samples 127 Z 102 Y 9.10..13.10
- PROFILE (5, 1) (8, 1) samples 127 Z 18 Y 8.94..9.30

## 執行與資料

ArmyControl 的部分類別整合既有選取和命令。群組先規劃再一起提交，分配原格與緊鄰六格，無法分配即拒絕。各軍以經過時間在地表與橋面採樣之間轉向、插值。ArmyManager 只保存最後完整抵達的節點，路段兩端與進度由當局 Session 保存，並驅動畫面。每格抵達呼叫 UpdatePosition，最終回 Idle 並清路線。建築與浮橋入口共用現有 HasArmy 查詢。停止保留進度，取消撤銷目的地，重新下令視方向沿原段繼續或折返。同局重載按進度復原。Phase 1 JSON 只包含節點和狀態，沒有跨程式重啟的路徑存檔。

每個路段保留來源和下一格，橋口互鎖，進入時先確認對岸空出。遇到迎面軍團可讓至側邊格。一般有靜止軍團時 2 秒後嘗試替代路線，移動中的隊列留出一次過橋與接坡所需的等待預算。單一受阻段最多重試三次，通行失敗回報停止。建築、通行狀態及下一節點於移動時驗證，前路失效時在安全節點重新規劃，必要時循原段退回。玩家可透過停止保留路段；尚未將停在橋上的指令視為自動讓路授權。

初次測試有一軍停在 (8,3)，單純加長等待後仍有一軍停在 (3,5)。友軍目的格 (3,4) 擋住出口。首次預約終點後仍發現字典走訪順序會使停在出口者先通過。改為明確的指令優先順序，橋頭優先讓需通過出口的隊伍前進，群組規劃避開先分配的目的格，再以完全相同的起始與目標區重測。下列 GROUP 逐一列出分配和實際格。五軍允許分流，未要求一律走同一座橋。

## Unity 測試紀錄

| 測試與原始紀錄 | 通過 |
|---|---|
| [EditMode](ArmyMovementV1/EditMode.xml) | 9/9 |
| [建築及經濟](ArmyMovementV1/PlacementPlay.txt) | 66 項 |
| [生成、選取與指令](ArmyMovementV1/ArmyPlay.txt) | 31/31 |
| [移動與尋路](ArmyMovementV1/Movement.txt) | 58/58 |

使用隔離 Unity 編輯器，EditMode 以 -runTests -testPlatform EditMode 執行。Play Mode 以 -batchmode -executeMethod ArmyPlayTests.Run 開啟同一份 RiverPass，重載並依序執行原有回歸和軍團移動案例。Phase 2 群組指令案例改用合法格 (7,5)，重載檢查按路段進度對照世界座標，保留原先的資料與選取檢查。原始 EditMode XML 已移除本機路徑。

移動測試由測試程式透過 ArmyManager 佈置起點，在 Play Mode 呼叫和每幀相同的 Advance 及 Sync，固定 0.1 秒步長。時間為遊戲步進秒，含單步取整；非人工操作秒數。檢查每一步的代理中心距離至少 3 公尺及節點互斥。雙橋由出入口外側實際走完全段與轉向。動態建築以暫時的 BuildingOccupancy 紀錄測試，不寫入場景。未執行正式編隊與戰鬥。

```text
PASS SpearInfantry (7, 6) (6, 6) (3, 6) (3, 5) 18.8s
PASS SpearInfantry (3, 5) (3, 6) (6, 6) (7, 6) 18.9s
PASS SpearInfantry (9, 1) (8, 1) (5, 1) (4, 1) 17.3s
PASS SpearInfantry (4, 1) (5, 1) (8, 1) (9, 1) 18.1s
PASS Archer (7, 6) (6, 6) (3, 6) (3, 5) 18.8s
PASS Archer (3, 5) (3, 6) (6, 6) (7, 6) 18.9s
PASS Archer (9, 1) (8, 1) (5, 1) (4, 1) 17.3s
PASS Archer (4, 1) (5, 1) (8, 1) (9, 1) 18.1s
PASS ShieldInfantry (7, 6) (6, 6) (3, 6) (3, 5) 18.8s
PASS ShieldInfantry (3, 5) (3, 6) (6, 6) (7, 6) 18.9s
PASS ShieldInfantry (9, 1) (8, 1) (5, 1) (4, 1) 17.3s
PASS ShieldInfantry (4, 1) (5, 1) (8, 1) (9, 1) 18.1s
PASS Cavalry (7, 6) (6, 6) (3, 6) (3, 5) 18.8s
PASS Cavalry (3, 5) (3, 6) (6, 6) (7, 6) 18.9s
PASS Cavalry (9, 1) (8, 1) (5, 1) (4, 1) 17.3s
PASS Cavalry (4, 1) (5, 1) (8, 1) (9, 1) 18.1s
```

### 路徑與效能

以下為本次執行值，搜尋統計含所有案例、失敗搜尋、同圖零啟發對照及多終點候選。expanded 為展開節點總數，maxNodes 為單次最大值。毫秒以 Stopwatch 測量，含首次地形取樣，不能視為遊戲幀率保證。

```text
PASS long route vs Dijkstra 14 nodes cost 17.10
PASS five armies, four types
PASS oncoming traffic clears south bridge 42.9
PLAN (7, 6) (6, 6) (3, 6) (3, 5) (3, 4)
PLAN (7, 5) (6, 6) (3, 6) (3, 5) (3, 4) (3, 3)
PLAN (8, 5) (8, 4) (8, 3) (8, 2) (8, 1) (5, 1) (4, 2)
PLAN (8, 6) (9, 6) (10, 5) (10, 4) (9, 4) (8, 4) (8, 3) (8, 2) (8, 1) (5, 1) (4, 1) (3, 2)
PLAN (9, 5) (9, 4) (8, 4) (8, 3) (8, 2) (8, 1) (5, 1) (4, 1) (3, 1) (2, 2) (2, 3)
GROUP (3, 4) actual (3, 4)
GROUP (3, 3) actual (3, 3)
GROUP (4, 2) actual (4, 2)
GROUP (3, 2) actual (3, 2)
GROUP (2, 3) actual (2, 3)
PASS five arrivals, queued, separation checked, 76.6s
SEARCH count 68 expanded 1407 maxNodes 158 meanMs 0.7907 maxMs 18.2929 waits 11 replans 10
```

正式專案的原檔與 Backups/ArmyPhase3/before.json、after.json 比對，除下列變更外均一致。階段 Git 差異存放於同目錄 phase3.patch。最終批次無 C# 錯誤或遊戲例外。Unity 授權用戶端訊息不影響此次執行。

## 變更檔案

- 修改 `Assets/ShanHe/Scripts/ArmyControl.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyHud.cs`
- 修改 `Assets/ShanHe/Scripts/ArmySceneChecks.cs`
- 修改 `Assets/ShanHe/Editor/ArmyPlayTests.cs`
- 新增 `Assets/ShanHe/Scripts/HexPathfinder.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyMovement.cs`
- 新增 `Assets/ShanHe/Scripts/RiverPassNavigation.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyMovementChecks.cs`
- 新增 `Assets/ShanHe/Scripts/HexPathfinder.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyMovement.cs.meta`
- 新增 `Assets/ShanHe/Scripts/RiverPassNavigation.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyMovementChecks.cs.meta`
- 修改 `docs/PROJECT_ROADMAP.md`
- 新增 `docs/ARMY_MOVEMENT_PATHFINDING_V1.md`
- 新增 `docs/ArmyMovementV1/EditMode.xml`
- 新增 `docs/ArmyMovementV1/ArmyPlay.txt`
- 新增 `docs/ArmyMovementV1/PlacementPlay.txt`
- 新增 `docs/ArmyMovementV1/Movement.txt`

## 限制與 Phase 4 介面

以單支軍團膠囊代理與格子預約測試，尚未製作正式兵種編隊、縮列、戰鬥、AI 或網路同步。未覆蓋所有起終點組合、異常強制拆橋、外部修改資料或長時間壓力。未注入實體鍵鼠，也未進行所有畫面解析度的人工驗收。世界座標顯示以現有代理高度為基準。Phase 4 可讀取 ArmyID、目前路段、剩餘節點、方向與進度來放置編隊，再以正式編隊寬度校正通道預約。不得由編隊另寫一套軍團座標。