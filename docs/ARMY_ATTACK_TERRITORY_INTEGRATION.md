# RiverPass 軍團攻擊與領土佔領整合

## 基準及操作

基準為 main f31520550b4f73aac4c90e4daa9404d227ebfa43 與本機 ThreeKingdoms3D。依此次授權提前接入領土核心。未將 Phase 6、7、8 標成全部完成。已對照 PROJECT_ROADMAP、TERRITORY_AND_BUILDING_SYSTEM_V1、ARMY_COMBAT_SYSTEM_V1、ARMY_MOVEMENT_PATHFINDING_V1、ARMY_FORMATION_SYSTEM_V1。正式場景仍沿用 387 格，未重建早期規格所述的 384 格。Git 基準缺少部分在地程式，特別是 BuildingPlacement 與 LocalTerritory，本次保留本機版本繼續修改。

- 左鍵選軍、Ctrl 加選或框選。右鍵點敵軍頭標、中心或代理士兵下達攻擊。依射程及視線找可站立的目標格，先為近戰安排位置。多軍共用攻擊對象、分別行軍，無法為整組找到位置會回報原因。已有合法射程則原地交戰。敵軍無需第二套控制器即可反擊。
- 右鍵空地沿用既有行軍。經過中立格不直接易主，在格內停留 3 遊戲秒才取得。相鄰敵地由一軍從已控制格進入，需 10 秒。敵方格只能作為推進終點，不能作為 A* 中繼站。橋梁依既有合法連線接通兩岸，禁止河床捷徑。若攻擊位置藏在敵方縱深，需要先取得相鄰土地。
- 停止、取消及新命令會清除原指定攻擊。已經交戰時保留 Phase 5 戰鬥鎖定，不藉取消命令逃避傷害。目標移動後重新評估，目標失效清除指令。弓兵遭遇近身威脅保留原先受壓限制。
- 右側選軍面板顯示戰鬥對象、損失、佔領百分比、剩餘秒數及暫停。未選軍時選格可看領土與積分。建築面板顯示所有者。原 TerritoryOverlay 依所有權事件更新邊界與色塊，視原格線開關顯示。

## 整合規則與範圍

- ArmyFront 是現有 ArmyControl 的部分類別。共用原有 ArmyManager、ArmyData、路徑預約、移動與 CombatManager。以軍團 ID 向 LocalTerritory 登記有效停留，移動中不佔領。每格只有一個計時器，兵力門檻為 Local.asset 的 500。當前軍團格位維持互斥，防守方接近時在合法攻擊距離發生交戰，不讓雙軍模型重疊。戰鬥停止計時，進攻方勝出繼續，陣亡、撤離、低於門檻會清除進度。
- 主城依 reservedXZ 前兩個平台及原安全間距排除。建築格仍阻擋一般路徑，只允許相鄰接收命令停在格內靠來向的一側。以世界碰撞射線及中間格阻擋視線，不讓目標所在的建築整格抹去接敵判定。
- 每個陣營各有一個 ResourceStock，使用同一個 BuildingManager 和占用表。所有權事件移轉原紀錄，保留 instanceId、耐久、施工階段與累計生產。田與林場立即按新主入帳。既有建造及修復介面維持本機玩家權限。
- 糧倉以單倉 storedFood 為來源，沿用浮點值，不動主城基礎存糧。移出舊容量後，舊主 40% 優先放入剩餘容量，放不下記在 Retained，與可用存糧分開，沒有另建資源倉庫。戰損 20%。新主先接收倉容，再存入 40%，超額記 Spoiled。重複指定同一所有者不會再次分配。未更改普通建築傷害及生產公式。
- 軍寨接收時解除原駐守關聯，在建築上保存上一任駐軍 ID 及勢力。原軍團留在原陣營，不給新主士兵，不代替後續撤退 AI。舊有測試駐軍標記也不會轉成真正軍團。
- 同局重新載入場景重建視圖，沿用記憶體中的軍團、領土、進度、建築與帳戶。退出 Play Mode 不保存整局。未製作攻城、勝負、完整戰術 AI、跨程序存檔或多人同步。

## 驗收

Unity 6000.7.1f1，以本機資產隔離副本跑 Unity Test Framework EditMode 和 ArmyPlayTests.Run。Play Mode 實際載入 Assets/ShanHe/Scenes/RiverPass.unity。下表按 XML 的 test-case 與各組 PASS 斷言分開計數。未把幀數或效能記錄計入。

| 原始紀錄 | 通過數 |
| --- | ---: |
| [Phase 1 EditMode](ArmyFrontV1/EditMode.xml) | 21 |
| [PlacementPlay](ArmyFrontV1/PlacementPlay.txt) | 66 |
| [ArmyPlay](ArmyFrontV1/ArmyPlay.txt) | 33 |
| [Movement](ArmyFrontV1/Movement.txt) | 58 |
| [Formation](ArmyFrontV1/Formation.txt) | 28 |
| [Combat](ArmyFrontV1/Combat.txt) | 21 |
| [Front](ArmyFrontV1/Front.txt) | 51 |

Play Mode 共 257 項。建築、經濟及 Phase 2 至 5 共 206 項，新增整合 51 項。最終批次編譯與測試未見 C# 錯誤或未處理例外。

| 要求 | 實際覆蓋與結果 |
| --- | --- |
| 1–4 主動攻擊 | 投影敵方實體到螢幕，呼叫右鍵共用 OrderAt，A 行軍接敵，B 自動反擊。停止、取消、重發及敵亡清除通過。五軍同指一敵，含兩弓、盾、槍、騎，逐軍檢查實際攻擊事件。 |
| 5–10 佔領 | (8,1) → (9,1) → (10,1)。499 拒絕、500 中立 3 秒、敵地 10 秒、離開重置。中途另報同陣營在場不加速。50% 遭遇反擊暫停，勝利延續，失敗歸零。 |
| 11–12 建築 | 實際建造四類。以 100 儲糧測拆分，舊方保留 40、損耗 20、新方 40，重複事件不加糧。由 A 行軍接收受損糧倉，9 秒仍屬 B，10 秒轉移。B 接收田與林場後各驗原帳及新帳，軍寨解除駐軍並保留原軍。 |
| 13–15 地圖 | 兩橋西端 (3,6)、(5,1) 與相鄰格雙向交戰，另由 Movement 測雙向過橋。禁止跳攻敵後與一般佔領兩主城。 |
| 16–17 重載及回歸 | 同局重載核對四軍、四棟建築、建築與領地一致、前駐軍及部分進度。另驗 Phase 5 十軍交戰重載與舊回歸組。 |

### 失敗與複驗

先前曾因記憶體不足退出，關閉正式編輯器後遇授權退出碼 198，重啟 Hub 恢復。這些啟動失敗未列入通過次數。首次整合測試失敗於田地入帳。追蹤顯示 B 從 120 到 123，A 也從 462.06 到 465.06。原因為先前 PlacementTests 的四棟建築隨同局重載保留，另一田地仍生產。在該測試結束後清除其測試局，再重載開始軍團檢查。保留兩帳獨立斷言與既有產量。

### 測試邊界

使用正式 Unity 遊戲程式，由測試程式指定雙方位置、領地、兵力及時間步長，部分案例以 1 名殘兵觸發勝負。B 進入建築格以管理介面設定位置，未測第二位玩家的輸入或 AI。右鍵走投影事件處理方法，未實際操作實體滑鼠或逐像素驗證 HUD。沒有把單次橋頭交火當成長時間對戰或地圖公平性驗收。

### 整合明細

~~~text
PASS no leap to enemy rear
PASS both capitals excluded
PASS march arrives (9, 1)
PASS 499 cannot capture
PASS neutral incomplete after two
PASS march arrives (8, 1)
PASS leaving resets
PASS march arrives (9, 1)
PASS 500 captures neutral in three
PASS march arrives (10, 1)
PASS hold enemy at four seconds
PASS same side no acceleration
PASS defender counterattack pauses actual claim
PASS victory retains progress
PASS enemy not early
PASS ten seconds excluding combat
PASS defender victory clears claim
PASS bridge order (3, 6)
PASS both fight at (3, 6)
PASS bridge order (5, 1)
PASS both fight at (5, 1)
PASS projected attack click
PASS stop clears directive
PASS reissue
PASS cancel clears directive
PASS resume approach
PASS A closes and attacks B
PASS dead priority cleared
PASS five share priority (11, -3)
PASS focus fire Archer
PASS focus fire ShieldInfantry
PASS focus fire SpearInfantry
PASS focus fire Cavalry
PASS focus fire Archer
PASS granary 40/20/40 and damaged HP 100
PASS no duplicate loot
PASS march arrives (11, -3)
PASS granary pending at nine
PASS granary returned at ten
PASS pending transfer Farmland
PASS received Farmland
PASS farm changes production account B 120->123/150 A 150.03->150.03 phase Operating produced 3.030001
PASS pending transfer LumberCamp
PASS received LumberCamp
PASS lumber changes production account
PASS garrison attached
PASS pending transfer MilitaryCamp
PASS received MilitaryCamp
PASS garrison retained by original army
PASS save partial occupation
PASS reload claims and buildings
~~~

最終原始執行紀錄保存於本機 Backups/FrontIntegration/river4.log 及 edit3.log。隔離副本的既有 Assets 除清單內程式變更外，與原始 SHA-256 一致。

## 修改清單與保護

- 修改 `Assets/ShanHe/Scripts/Army/CombatManager.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyBattle.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyControl.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyHud.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyMovement.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyRanks.cs`
- 修改 `Assets/ShanHe/Scripts/MapInteraction.cs`
- 修改 `Assets/ShanHe/Scripts/RiverPassNavigation.cs`
- 修改 `Assets/ShanHe/Scripts/Placement/BuildingManager.cs`
- 修改 `Assets/ShanHe/Scripts/Placement/BuildingPlacement.cs`
- 修改 `Assets/ShanHe/Scripts/Placement/LocalTerritory.cs`
- 修改 `Assets/ShanHe/Editor/ArmyPlayTests.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyFront.cs`
- 新增 `Assets/ShanHe/Scripts/FrontChecks.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyFront.cs.meta`
- 新增 `Assets/ShanHe/Scripts/FrontChecks.cs.meta`
- 新增 `docs/ArmyFrontV1/EditMode.xml`
- 新增 `docs/ArmyFrontV1/PlacementPlay.txt`
- 新增 `docs/ArmyFrontV1/ArmyPlay.txt`
- 新增 `docs/ArmyFrontV1/Movement.txt`
- 新增 `docs/ArmyFrontV1/Formation.txt`
- 新增 `docs/ArmyFrontV1/Combat.txt`
- 新增 `docs/ArmyFrontV1/Front.txt`
- 修改 `docs/PROJECT_ROADMAP.md`
- 新增 `docs/ARMY_ATTACK_TERRITORY_INTEGRATION.md`

本機 Backups/FrontIntegration 保存修改前來源、before.json、after.json、changes.csv 和 integration.patch。還原前先比對 after.json，保留之後的使用者變更。以備份覆回修改過的原檔，移出清單中的新增檔。未 Commit 或 Push。
