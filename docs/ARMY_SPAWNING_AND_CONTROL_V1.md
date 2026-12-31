# Phase 2｜軍團生成與玩家控制 V1.0

本機 ThreeKingdoms3D、Unity 6000.7.1f1、Built-in。基準 [08c2036](https://github.com/dennischu0116-boop/threekingdom/commit/08c2036403124e509499caf921500d211bdd8d4b)。本階段為同機資料與場景控制，等待玩家手動驗收。

## 原有系統

核對 PROJECT_ROADMAP、ARMY_CORE_IMPLEMENTATION_V1、正式武將規則及本機 Phase 1 實作與測試。本機開始時有 27 份 C#、18 個 Prefab。RiverPass 的 MapInteraction 綁定 StrategyCamera、Terrain、字型、領地與建造，使用 UnityEngine.Input 與縮放 IMGUI。未見獨立 PlayerController、正式兵種或武將模型、招募完成事件、正式玩家目錄。沿用原輸入和鏡頭，未修改地圖檔。GitHub 原先只包含文件及 Phase 1 子集，本次補上直接修改到的既有腳本及其 meta，仍須原本機 Unity 專案才能完整開啟 RiverPass。

## 操作

1. 在 Assets/ShanHe/Scenes/RiverPass.unity 進入 Play Mode。依本機 Local 配置，以 A 魏及 B 蜀測試，單一操作者依序為兩方各選五名武將，前兩位出陣。必須保留四種兵種，可再次點擊移除或重選。每支初始 1,500 人，預備三將。開局只驗證部署，沒有扣糧交易。
2. 玩家控制 A 方，藍色代表己軍，紅色代表敵軍。這些膠囊與標籤是程式測試代理。左鍵單選，Ctrl 加選或移除，任意方向拖框選取，Ctrl 拖框追加，點空地清除。中鍵、WASD 或方向鍵平移，右鍵拖曳和 Q/E 旋轉，滾輪縮放。建造模式優先接收點擊。
3. 右鍵短按指定共同目標。軍團狀態記為 Moving，面板明示尚未行軍，位置不變。取消命令與停止均撤銷本階段待執行的命令。Esc 撤單並清除選取。單選可定位、二次確認解散。
4. 右側顯示軍名、武將、陣營、總數、四種分項、士氣、糧食、狀態及目標。多選顯示各將姓名、合計兵力與糧食、平均士氣與不同狀態。介面只讀 ArmyData 快照。

## 資料與場景

- ArmyControl 由現有 MapInteraction 建立。Session 只保留兩個原 ArmyManager 及待執行目標，實體以 ArmyID 查找，無軍團場景資料庫。每次進入新的執行階段重設，同局重載以管理器重新生成，選取隨場景清空。離開執行階段後指令不持久化。
- 出生依 Local.asset 前兩個主城保留矩形中心距離排序，再以 q、r 決定同距順序。檢查實際己方領土、格網、Terrain、河流、陡坡、保留區、已建造格、浮橋及 4 × 6 × 4 公尺代理碰撞範圍。雙方先以暫時的對局驗證，完整才部署。建築驗證反向排除軍團現佔格。代理模型不加入物理阻擋。實測出生格如下，座標為軸向 q,r。

- P1 (8, 6)
- P1 (9, 8)
- P2 (2, 0)
- P2 (-2, 3)

- Phase 1 ArmyManager 新增 Revision 使同步能辨別資料改變。解散回收武將，EliminateArmy 釋放名額並永久排除本局被消滅武將。一般存檔仍用 v1，有消滅紀錄才寫 v2，保留 v1 讀取。此處未製作戰損判定。
- CompleteRecruitment 只供可信的招募完成端傳入玩家、預備武將與兵種數量。沿用五軍上限、固定兵種及指揮官驗證。本機沒有實際招募及授權扣款服務，未新增免費招募或修改經濟公式。

## 測試

| 執行方式 | 實際結果 |
|---|---|
| [Unity EditMode](ArmyControlV1/EditMode.xml) | 9/9，原 8 項及新增消滅、存讀與保留名額測試 |
| [RiverPass Play Mode](ArmyControlV1/ArmyPlay.txt) | 31/31，含雙方出生、重複部署、單軍生成、佔用、投影點選、多選、反向框選、敵軍排除、非法與群組指令、UI 資料、解散、位置同步及重載 |
| [既有 PlacementTests](ArmyControlV1/PlacementPlay.txt) | 66 項 PASS，涵蓋建造、資源扣款、糧倉、獨立生產、修復及重建 |

在完整隔離副本執行 Unity 批次 EditMode 和 Play Mode。可在副本用 -batchmode -runTests -testPlatform EditMode -testResults 指定 XML 路徑，另以 -batchmode -executeMethod ArmyPlayTests.Run 進行場景測試，後者自行結束並在 Library 輸出兩份文字紀錄。XML 已移除本機路徑。

實際載入 RiverPass，程式透過攝影機投影、地面射線及共用選取方法驗證，並呼叫正式管理器與 UI 摘要。沒有注入作業系統滑鼠鍵盤事件，尚未人工驗收按鍵手感、所有解析度下的排版與字型。最終批次編譯無 C# 錯誤或遊戲例外，Unity 授權用戶端訊息與原有 PlacementTests 靜態欄位警告 UAL0010、UAL0013 未阻止測試。完整遊戲建置與多人未測。原場景、地形、橋梁物件、主城、Prefab、Packages 與 ProjectSettings 均以 SHA-256 核對。

## 修改清單

- 修改 `Assets/ShanHe/Scripts/Army/ArmyManager.cs`
- 修改 `Assets/ShanHe/Scripts/MapInteraction.cs`
- 修改 `Assets/ShanHe/Scripts/StrategyCamera.cs`
- 修改 `Assets/ShanHe/Scripts/Placement/BuildingManager.cs`
- 修改 `Assets/ShanHe/Scripts/Placement/LocalPontoons.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyControl.cs`
- 新增 `Assets/ShanHe/Scripts/ArmyHud.cs`
- 新增 `Assets/ShanHe/Tests/Editor/ArmyLossTests.cs`
- 新增 `Assets/ShanHe/Scripts/ArmySceneChecks.cs`
- 新增 `Assets/ShanHe/Editor/ArmyPlayTests.cs`
- 沿用原檔並同步 `Assets/ShanHe/Scripts/MapInteraction.cs.meta`
- 沿用原檔並同步 `Assets/ShanHe/Scripts/StrategyCamera.cs.meta`
- 沿用原檔並同步 `Assets/ShanHe/Scripts/Placement/BuildingManager.cs.meta`
- 沿用原檔並同步 `Assets/ShanHe/Scripts/Placement/LocalPontoons.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyControl.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmyHud.cs.meta`
- 新增 `Assets/ShanHe/Tests/Editor/ArmyLossTests.cs.meta`
- 新增 `Assets/ShanHe/Scripts/ArmySceneChecks.cs.meta`
- 新增 `Assets/ShanHe/Editor/ArmyPlayTests.cs.meta`
- 修改 `docs/PROJECT_ROADMAP.md`
- 新增 `docs/ARMY_SPAWNING_AND_CONTROL_V1.md`
- 新增 `docs/ArmyControlV1/EditMode.xml`
- 新增 `docs/ArmyControlV1/ArmyPlay.txt`
- 新增 `docs/ArmyControlV1/PlacementPlay.txt`

## 限制及後續依賴

目前限定本機 RiverPass 配置。玩家 ID 與陣營 ID 分開傳入，測試對應為 1/魏、2/蜀，沒有網路授權。未整合正式美術。後續若替換代理，需經確認的四兵種外觀、陣營識別素材與碰撞規格。未下載第三方素材。

Phase 3 可從 ArmyControl.Target(armyID) 讀取格子意圖，透過 ArmyManager 更新已驗證的正式位置與狀態。多軍同一目標只是意圖，實際路徑、抵達分配、阻塞重算、碰撞與隊形尚未實作。本階段沒有開發 A*、戰鬥或 AI。
