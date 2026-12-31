# Three Kingdoms 3D 軍團核心資料驗收 V1.0

Phase 1 / 10 · 本機開發與自動驗證完成，待使用者審核。開發時未寫入 GitHub。本次僅發布文件及驗收紀錄。未啟動 Phase 2。

## 基準與原有系統

Unity 6000.7.1f1。核對 [GitHub main 快照](https://github.com/dennischu0116-boop/threekingdom/tree/eeeb818d719602aa68fd3af94911ed004e30bb60/docs) 的 PROJECT_ROADMAP、GENERAL_UNIT_SYSTEM_V1 §3–8、ARMY_MOVEMENT_COMBAT_AND_FORMATION_V1 軍團規格與 §9、ECONOMY_SYSTEM_V1 §5、TERRITORY_AND_BUILDING_SYSTEM_V1 及 CURRENT_GAME_SYSTEM_AUDIT。遠端是文件基準，本機 Unity 根目錄並非 Git 工作樹。原本機缺少路線圖，本次從該快照取回，僅更改 Phase 1 進度列。

盤點 Assets/ShanHe 下原 24 個 C# 檔。Scripts/Placement/PlacementProfile.cs 有 int playerId，LocalTerritory.cs 使用 int 陣營與 Report 的軍團存在資料，未提供玩家帳號或武將所有權服務。沿用 1 魏、2 蜀、3 吳、4 第四陣營，武將文件稱第 4 勢力為袁紹。BuildingManager.cs 使用字串實例 ID，駐軍為字串參照。SliceSettings.cs 與領土以軸向 q,r 對應地圖。MapInteraction 的即時 UI 不參與驗證。Editor/PlacementTests.cs 有 JsonUtility 往返測試，未見軍團存檔、武將目錄、正式軍團管理器或測試 asmdef。原 manifest 未啟用 Test Framework，新增 Unity 內建 1.9.0，鎖檔由 Unity 解析內建 NUnit 2.1.1。未接入外部服務。

## 規則差異與處理

- 本次要求保留四個兵力欄，經濟及軍團規格限定單一兵種。四欄完整保存，僅該武將固定兵種可非零。四種各自可管理，混兵拒絕。依武將名單順序固定 GeneralID 1–32，每勢力連續八號，每兩人依序為盾、槍、弓、騎。無既有武將 ID 可沿用，後續不可重新排序。
- 八選五必須為同勢力、不同人、四兵種齊全。AssignGeneral 和 RemoveGeneral 只作用在開局槽 0、1。合法兩將一起建立兩筆各 1,500 人資料，餘三將預備。開始後禁止換將或解除現役指揮官。解散按本次要求釋放武將及名額，保留歷史紀錄。正式戰鬥消滅按武將文件 §8.3 應永久耗用該將，本期不實作，不可用解散代替。
- 軍團 Food 是本團非負整數欄位，初始 0 代表未撥入。士氣初始 100，僅接受 0–100。未執行開局扣糧、招募、補給、戰損或領土操作。不得把建立資料視作已完成經濟交易。

## 資料與呼叫方式

ShanHe.Army 獨立組件使用 ShanHe.ThreeD 命名空間。ArmyData.cs 定義唯讀值快照、GeneralRoster、UnitComposition 與列舉。ArmyManager.cs 包含對局註冊、單玩家管理和內部版本化快照。無 GameObject、單例或場景啟動依賴。

| 資料 | 型別與限制 |
|---|---|
| ArmyID、ArmyName | Guid N 格式字串，全對局查重含解散紀錄。名稱不可空白 |
| PlayerID、FactionID、GeneralID | int，依可信註冊、陣營與鎖定名單驗證 |
| UnitComposition、SoldierCount | shield、spear、archer、cavalry 四個 int，以 long 加總及驗證，結果 0–5,000。總數唯讀，無第二份可寫值 |
| Morale、Food | int，範圍如上 |
| Position | Vector2Int，x 為 q、y 為 r，未做尋路或可通行檢查 |
| ArmyState | Idle、Moving、Fighting、Retreating、Occupying、Defending、Disbanded。最後一種僅能經解散進入且不可修改 |
| Formation、CreatedAt | Formation.Unspecified 預留，UTC Unix 毫秒 long |

1. 可信對局持有 ArmyMatch，Register(player, faction, selection, out manager) 驗證正整數玩家、唯一所有權及名單。只分發所屬 ArmyManager。未註冊無入口。對局不可交給非可信 UI。現行一勢力八將互斥，無法同勢力兩人各鎖五將。
2. 使用 AssignGeneral、RemoveGeneral、StartDeployment(first, second) 建立開局資料。GetPlayerArmies、GetFactionArmies 僅回傳自己的現役快照。GetArmy(id) 含自己的解散紀錄，未知回 null。Reserves 回傳可用將領副本。
3. CreateArmy 驗證上限五軍、名單、唯一指揮及固定兵力。UpdateArmy 或 UpdateSoldiers、UpdateMorale、UpdateFood、UpdatePosition、UpdateArmyState 先改副本再驗證，成功才交換。DisbandArmy 保留原 ID 和歷史將領，釋放現役占用。命令沿用專案 null 成功、非空錯誤字串失敗。
4. ArmyMatch.Save(player) 對已開局玩家輸出版本 1 JSON，未知或未部署回 null。以相同註冊名單呼叫 Load(player,json)，驗證持有人、名單、欄位、全局 ID 與每筆資料後整批替換。格式限定本版本 JsonUtility 原樣輸出，重排、縮排及增減欄位均拒絕。草稿未存，未提供跨版本轉換。此為本機可信快照，非防竄改或網路授權。磁碟路徑交給呼叫方。

## 驗收紀錄

[EditMode 測試 XML](ArmyCoreV1/EditMode.xml)（已移除本機路徑） · [RiverPass Play Mode 逐項紀錄](ArmyCoreV1/playproof.txt)

在 Library/ArmyCheck 隔離副本以 Unity -runTests -testPlatform EditMode 執行全部可發現測試。8/8 通過，失敗 0、跳過 0。可在 Unity Test Runner 的 EditMode 選 Run All 重跑。

| 驗收項目 | 測試與結果 |
|---|---|
| 1–4 建立、唯一 ID、歸屬及指揮 | Catalog、InvalidRegistration、DraftAndLock、FourTypesLimitAndRelease 通過。另逐名比對規格 32/32 |
| 5–8 兵力、上限、解散 | FourTypesLimitAndRelease、AtomicUpdates 通過，涵蓋負數、超限、加總溢位、混兵、五軍滿額與再建 |
| 9 玩家隔離 | Isolation 通過，跨玩家讀寫、解散、指派、錯誤存檔拒絕 |
| 10 儲存讀取 | DiskRoundTrip 寫入暫存檔並重建對局，RejectCorruptSnapshot 驗證損毀、重複 ID 與讀檔失敗原子性，通過 |
| 11–13 自動化、編譯與錯誤 | EditMode 8/8，Unity 編譯成功。批次紀錄檢查見下 |
| 14 原有功能 | 隔離副本開啟 RiverPass.unity 進入 Unity Play Mode，呼叫原 PlacementTests.Run，66 項 PASS，包含地表、放置、領土、建築生命週期等。未覆蓋所有遊戲流程 |
| 15 地圖保護 | 原 Assets 與 ProjectSettings 所有檔案 SHA-256 不變，含 RiverPass、TerrainData、主城、雙橋及既有程式 |

EditMode.log 及 play.log 未見 C# 編譯錯誤、遊戲例外或 Shader 錯誤。首次匯入及兩次測試均有 Unity LicensingClient 驗證與 Access token 更新訊息，未阻止測試。未檢查日常互動 Editor 的歷史 Console。

## 變更與還原

新增檔案含 Unity 自動生成的 meta，以下相對專案根目錄。

- 新增 `Assets/ShanHe/Scripts/Army.meta`
- 新增 `Assets/ShanHe/Scripts/Army/ArmyData.cs`
- 新增 `Assets/ShanHe/Scripts/Army/ArmyData.cs.meta`
- 新增 `Assets/ShanHe/Scripts/Army/ArmyManager.cs`
- 新增 `Assets/ShanHe/Scripts/Army/ArmyManager.cs.meta`
- 新增 `Assets/ShanHe/Scripts/Army/ShanHe.Army.asmdef`
- 新增 `Assets/ShanHe/Scripts/Army/ShanHe.Army.asmdef.meta`
- 新增 `Assets/ShanHe/Tests.meta`
- 新增 `Assets/ShanHe/Tests/Editor.meta`
- 新增 `Assets/ShanHe/Tests/Editor/ArmyCoreTests.cs`
- 新增 `Assets/ShanHe/Tests/Editor/ArmyCoreTests.cs.meta`
- 新增 `Assets/ShanHe/Tests/Editor/ShanHe.Army.Tests.asmdef`
- 新增 `Assets/ShanHe/Tests/Editor/ShanHe.Army.Tests.asmdef.meta`
- 新增 `docs/ARMY_CORE_IMPLEMENTATION_V1.md`
- 新增 `docs/PROJECT_ROADMAP.md`
- 修改 `Packages/manifest.json`
- 修改 `Packages/packages-lock.json`
- 刪除 0 檔

備份 Backups/ArmyPhase1 保留原 Assets、ProjectSettings、Packages、docs 共 2,290 檔及 before.json。after.json 為交付快照。git-before.txt 記錄工作樹狀態，phase1.patch 使用 git diff --no-index，相對本機基準。roadmap.patch 單獨對照遠端原文。EditMode.xml、playproof.txt 及批次日誌在同一備份目錄。本機驗收副本與備份不屬遊戲檔案。

還原時先關閉 Unity，核對 after.json 以避免覆寫後續修改。從備份還原 Packages 兩檔，只移走本次新增的程式、組件、測試、對應 meta 和兩份文件。用 before.json 複核原檔。無需還原地圖。

## 已知限制與 Phase 2 接點

尚無正式玩家目錄、登入權限與正式存檔服務。由可信主機負責註冊與快照，單執行緒操作。尚未執行真實對局、全 UI、多人、建置平台或長時間壓力驗證。Phase 2 須提供已驗證玩家、已確認名單與開局格，先處理經濟授權，再使用部署與建立介面，透過 ID 綁定顯示並取回快照。不可直接把 playerId 當 factionId。未製作生成、控制、招募、移動、碰撞、戰鬥、AI 或新美術。
