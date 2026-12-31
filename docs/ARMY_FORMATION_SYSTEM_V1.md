# Phase 4｜兵種與軍團隊形 V1.0

## 結論與基線

以 main 的 87fa9d2d19cd80dada963a7a350e344310598420 為基線。驗收範圍為 Unity 6000.7.1f1、Built-in、RiverPass 場景與立體代理。保留 Phase 1 ArmyMatch、ArmyManager、GeneralRoster 的武將固定兵種與每人五軍限制。沿用 Phase 2 的 ArmyControl、ArmyHud、軍團 ID、選取錨點與輸入，沿用 Phase 3 的 387 格、HexPathfinder、橋面網格、路段預約與移動命令。沒有調整戰鬥、地圖或經濟數值。

## 操作

沿用左鍵、Ctrl 加選、框選、右鍵下令、停止、繼續及 Esc。右側顯示所選兵種、兵力、現行排列、戰陣偏好與整理進度。點橫列、縱列、方陣或疏列對當前己方選取生效。「混合」代表各軍設定不同。編入所選可記住 2 至 5 支己軍，重新編入會替換名單。選取編隊可召回，解除編隊保留軍團。編組是本局的選取捷徑，不共用槽位、兵力或尋路。

## 資料、尺度與變陣

- ArmyData.Layout 提供 FormationPlan 值副本。透過 ArmyManager.SetFormation 驗證並套用。戰鬥偏好 battle 與生效陣形 active 分開，marching、narrow、adjusting、heading 分別代表行軍、縮列、調整及世界偏航角。JSON v3 將設定和軍團記錄按同一順序保存，驗證筆數與欄位。舊 v1、v2 使用預設方陣。重載時以軍團資料及仍存在的命令重建，暫態插值從有效排列恢復，未保存每幀姿勢或跨程序完整行軍。
- FormationSystem.Layout 依兵力、列寬、半徑和間距計算局部座標，末排居中並校正重心。橫列預設 8 欄，可設 6 至 8。縱列預設 4 欄，可設 3 至 4。方陣取人數平方根向上取整。疏列預設 5 欄，可設 4 至 5，間距乘 1.23。spacing 可設 1 至 1.06。這些是配合現有地圖的顯示參數。
- 六角格半徑 12 公尺。每軍顯示數取兵力除以 6 後開平方並向上取整，上限 20。每個立體代理對應連續兵員區間，SoldierPosition 可取各兵員的子格世界位置。1,500 人使用 16 個代理。邏輯位置不等於 1,500 個獨立物理剛體或骨架。碰撞以代表小隊為單位。
- 盾、槍、弓、騎的平面半徑分別為 0.31、0.32、0.34、0.46 公尺。標準中心間距為半徑的 3.04 倍。這是代理碰撞與排列尺度，未變更攻防數值。整隊沿同一條路徑，步兵每秒最多轉 130 度，騎兵 80 度。固定數量變陣使用最小總平方位移配對與 0.78 秒平滑插值，連續命令待前次配對結束再整理。

## 行軍及橋梁

行軍預設縱列，前後間距再乘 1.12，讓相同行列數的縱列與方陣有不同輪廓。路段開始前以整軍最遠槽位加半徑檢查路段對其他軍團的間隙，再沿用原有預約、等候與改道。橋面碰撞體提供寬度與逐小隊垂直射線落腳點。中心進入橋頭前後 10 公尺緩衝時縮為 3 欄，離開後恢復一般行軍寬度，停在橋上保留窄列。陸地按鄰近障礙物包圍盒估計淨寬，林地與林緣取至多 6 公尺，行軍淨寬低於 7 公尺縮列。這個值是保守估算，未建立逐道路寬度資料。停止於一般陸地或抵達後恢復所選戰陣。若行軍中改陣，先更新戰陣偏好。

## 美術與動畫交接

參考包的六張圖片僅供辨識造型，未加入遊戲或上傳。專案缺正式士兵、戰馬、骨架與對應動畫。原膠囊保留為隱藏錨點。ArmyFigures 即時建立帶盔甲及藍紅識別的立體測試幾何，盾兵持盾、槍兵直立槍、弓兵帶弓及箭袋，騎兵的馬身與騎手共用網格。以腿部擺動、軀幹起伏與整隊旋轉表達走動、待命、轉向和變陣。按兵種共用網格、按敵我共用材質，縮編停用多餘模型，解散或場景結束釋放。

待提供具使用權的 ShieldInfantry、SpearInfantry、Archer、Cavalry 四個 3D Prefab，放於 Resources/ArmyUnits，檔名對應列舉。腳底原點、Y 向上、Z 朝前，保持上述代理半徑。步兵建議 Humanoid，手和背部預留裝備掛點。騎兵用共根 Generic 馬骨架與鞍座掛點，騎手與馬共用時間軸。關閉 root motion，移動由 ArmyControl 驅動。Animator 預設 Idle，布林參數 Walk、Turn、FormationChange。未引入跑速差。Run、Attack、Death 待相應設計與素材，再接動作事件。未實作戰鬥加成或 AI。

## Unity 驗收

使用完整專案隔離副本。EditMode 執行 Unity Test Framework。Play Mode 以 Unity 批次模式執行 ArmyPlayTests.Run，載入 RiverPass，執行建築測試、重載場景、部署與操作、再次重載、移動和隊形驗證。路線以 0.1 秒手動推進正式執行器，取樣效能時回到正常逐幀更新。

| 測試紀錄 | 通過 | 範圍 |
|---|---:|---|
| [EditMode](ArmyFormationV1/EditMode.xml) | 15/15 | 既有 9 項、四陣型、0 至 5,000 人奇偶樣本、間距與配對、存讀及舊檔 |
| [場景](ArmyFormationV1/ArmyPlay.txt) | 33/33 | 選將、兩城外部署、敵我、點選與框選、解散、重載與戰陣偏好 |
| [移動](ArmyFormationV1/Movement.txt) | 58/58 | A*、主城及不可通行格、四兵種雙向雙橋、阻塞、改令、反向與排隊 |
| [隊形](ArmyFormationV1/Formation.txt) | 28/28 | 橋面、轉向、森林、間距、五軍、UI 與效能 |
| [建築與經濟](ArmyFormationV1/PlacementPlay.txt) | 66/66 | 原 PlacementTests |

北橋 (3,6) ↔ (6,6)，南橋 (5,1) ↔ (8,1)。四兵種共 16 組逐一驗證到達、實際經過指定橋，並於橋中央檢查所有代理腳下是否有橋面。檢查各隊內部站位半徑、隊際包圍範圍及接近時各代理圓盤。下列統計中 steps 為檢查步數，deckFeet 為橋面落腳取樣數，其他地形與轉向計數以軍團步次累計。

~~~text
SAMPLES steps 5831 deckFeet 34469 narrow 7288 forest 2985 turns 661 ramps 164
PROFILE local 5 x 1500 figures 80 total armies 7 total figures 112
END (3, 4)
END (3, 2)
END (3, 3)
END (4, 2)
END (2, 3)
FPS frames 60 seconds 0.497 fps 120.72 updates 60 meanMs 1.3080 peakMs 2.3536
PROFILE (3, 6) (6, 6) samples 127 Z 102 Y 9.10..13.10
PROFILE (5, 1) (8, 1) samples 127 Z 18 Y 8.94..9.30
PASS opposing bridge traffic 40
PASS oncoming traffic clears south bridge 42.9
PASS five arrivals, queued, separation checked, 76.6s
~~~

## 效能與限制

每軍只使用一條 Phase 3 路徑。當排列、縮列或代表數量改變才重建目標槽位。上述 FPS 是編輯器批次 60 幀短樣本，meanMs 與 peakMs 僅量測 UpdateRanks，不含完整渲染、尋路和所有同步成本。五軍同時跨橋與變陣由獨立檢查驗證，效能取樣為五軍下令後的起步段，不能推算正式模型或玩家裝置幀率。

- 測試涵蓋 850×488、1280×720、1920×1080、640×360 的面板邊界計算，未逐一切實體螢幕解析度或人工驗收字形與滑鼠手感。
- 兵力跨顯示數門檻時重設代理格位，未模擬個別士兵補位動畫。物理檢查採代理足跡及橋面射線，未驗證正式長槍尖、拉弓、馬腿蒙皮逐三角形碰撞，亦未窮舉任意新增障礙。未驗證正式 Animator、美術或完整跨程式讀檔。
- Phase 5 可讀取 ArmyData.Layout、軍團兵種及 SoldierPosition，戰鬥事件與美術驗收留待後續。此次未啟動 Phase 5。

## 變更與還原

- 修改 `Assets/ShanHe/Scripts/Army/ArmyData.cs`
- 修改 `Assets/ShanHe/Scripts/Army/ArmyManager.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyControl.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyHud.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyMovement.cs`
- 修改 `Assets/ShanHe/Scripts/MapInteraction.cs`
- 修改 `Assets/ShanHe/Scripts/StrategyCamera.cs`
- 修改 `Assets/ShanHe/Scripts/RiverPassNavigation.cs`
- 修改 `Assets/ShanHe/Scripts/ArmyMovementChecks.cs`
- 修改 `Assets/ShanHe/Scripts/ArmySceneChecks.cs`
- 修改 `Assets/ShanHe/Editor/ArmyPlayTests.cs`
- 新增 `Assets/ShanHe/Scripts/Army/FormationSystem.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyFigures.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyRanks.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyFormationChecks.cs`
- 新增 `Assets/ShanHe/Tests/Editor/FormationTests.cs`
- 新增 `Assets/ShanHe/Scripts/Army/FormationSystem.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyFigures.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyRanks.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyFormationChecks.cs.meta`
- 新增 `Assets/ShanHe/Tests/Editor/FormationTests.cs.meta`
- 修改 `docs/PROJECT_ROADMAP.md`
- 新增 `docs/ARMY_FORMATION_SYSTEM_V1.md`
- 新增 `docs/ArmyFormationV1/EditMode.xml`
- 新增 `docs/ArmyFormationV1/ArmyPlay.txt`
- 新增 `docs/ArmyFormationV1/PlacementPlay.txt`
- 新增 `docs/ArmyFormationV1/Movement.txt`
- 新增 `docs/ArmyFormationV1/Formation.txt`

本機 Backups/ArmyPhase4 保存原檔、before.json、after.json 與 phase4.patch。還原時先關閉 Unity，核對 after.json 以保護後續工作，再由備份還原修改檔並移出本次新增檔。比對範圍為 Assets、Packages、ProjectSettings、docs，無刪除，地圖場景、TerrainData、橋梁、初始領土與美術資產均維持原始雜湊。
