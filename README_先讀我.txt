深海拉麵屋 / Deep Sea Ramen
Unity 2022.3.62f3，2D 可玩原型 v0.1

開啟方式（Windows）
1. 將 ZIP 全部解壓縮。不要直接在壓縮檔內開啟。
2. Unity Hub → Projects → Add → Add project from disk。
3. 選擇 DiveRamen 資料夾（這個資料夾內應該看到 Assets、Packages、ProjectSettings）。
4. 使用 Unity 2022.3.62f3 或同系列 2022.3 LTS 開啟，等待第一次匯入。
5. 在 Project 面板開啟 Assets/Scenes/DeepSeaRamen.unity。
6. 將 Game 視窗比例設為 16:9，按上方 Play 即可試玩。
若中文字顯示方塊，請確認 Windows 安裝 Microsoft JhengHei（微軟正黑體）或其他繁體中文系統字型。

玩法
海底：初始免費水肺、捕魚網；WASD / 方向鍵控制潛水員，滑鼠點擊附近魚類。捕獲視窗顯示魚名、稀有度、價值與數量。五隻或氧氣用完回店。Bloop 為隨機時機出現的特殊事件；Bloop 和大白鯊作收藏獎勵，不入料理庫存。
拉麵店：開始煮麵，4 到未滿 8 秒取出為剛好；打開拉麵選單、選食材後確認返回，按出餐。海鮮料理消耗一份存貨。普通拉麵不耗海鮮。可查看今日推薦（目前不強制符合指定訂單）。
拉麵選單：三種湯底、四種基本配料、捕獲海鮮與加購功能。六種海鮮可直接購買，其他捕獲種類可循環選取。預覽即時更新。移除大型固定空碗背景，改成獨立食材與空碗圖層。
裝備商店：水肺、釣具、魚叉、蛙鞋、捕魚網；釣竿在本遊戲是簡化的捕魚距離升級，魚叉可捕大型魚；蛙鞋移動更快，進階水肺延長氧氣。
金幣、庫存、圖鑑跨畫面共享，但關閉 Play 後不會保留。畫面淡入淡出約半秒。

核心程式 Assets/Scripts/DeepSeaRamen.cs；所有圖片 Assets/Resources/Art。
四個畫面目前使用同一個 Unity Scene + C# 即時 UI（OnGUI）管理，避免切場景重載造成卡頓。各個畫面由 DrawDive、DrawRestaurant、DrawMenu、DrawEquipment 建立，因此不必手動綁定 UI 元件。這版不能在 Hierarchy 直接拖曳這些執行時 UI 元件；需修改 C#，後續可以改成 Canvas Prefab。
魚和潛水員使用原創像素風素材；店面與料理延續原本原創手繪 2D 素材。介面使用復古深藍、金色方形框。之前的拉麵選單大碗背景保留在素材目錄，但沒有使用。
目前使用原始素材表，物件部分可能需要微調分割、透明邊緣和比例。沒有正式游泳逐幀動畫、音效或音樂。
已靜態檢查專案文件和資源路徑，但沒有可用 Unity Editor 進行實機編譯與 Play 測試。遇到紅色 Console 錯誤，把完整畫面截圖給我。
