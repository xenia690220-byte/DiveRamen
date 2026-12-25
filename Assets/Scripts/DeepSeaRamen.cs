using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

// 2D game pages share the same state. No external plug-ins required.
public sealed class DeepSeaRamen : MonoBehaviour
{
    const float W=1280,H=720;
    enum ScreenPage { Title, Diving, Restaurant, Menu, Equipment, Farm }
    ScreenPage page=ScreenPage.Title, next;
    const int SaveVersion=4;
    bool sessionStarted, hasSave, confirmNew, smoothFish;
    string saveMessage="";
    int seafoodPage;
    readonly List<int> seafoodOrder=new List<int>();
    readonly bool[] recipeUnlocked=new bool[17];
    [Serializable] class SaveData {
        public int version=SaveVersion, coins=120, sold, order, tool=7;
        public int chefRank, stoves=1, pans=1, missed;
        public int[] inventory, discovery, farmStock, farmRemaining;
        public bool[] gear, recipes;
    }
    string SavePath { get { return Path.Combine(Application.persistentDataPath,"deep_sea_ramen_v02.json"); } }

    float fade=1, phaseTime, noticeTime; int phase=2;
    string notice="";
    Texture2D sea,kitchen,shop,fishAtlas,foodAtlas,gearAtlas;
    Font font;
    readonly Dictionary<string,GUIStyle> styles=new Dictionary<string,GUIStyle>();
    readonly Color navy=new Color32(16,35,52,255), panel=new Color32(23,52,66,245), ink=new Color32(250,246,235,255), gold=new Color32(230,191,120,255), teal=new Color32(78,167,155,255), dark=new Color32(7,19,28,255);
    readonly string[] names={"沙丁魚","鯖魚","紅鯛","鮭魚","鮪魚","比目魚","鮮蝦","螃蟹","魷魚","章魚","鮟鱇魚","旗魚","大白鯊","Bloop","鱸魚"};
    readonly int[] rarity={0,0,0,1,1,1,0,1,1,2,3,2,3,4,0};
    readonly int[] prices={20,25,30,55,70,45,30,60,50,95,180,130,250,800,25};
    readonly string[] ranks={"普通","稀有","罕見","超稀有","傳說"};
    readonly Color[] rankColors={new Color32(152,173,183,255),new Color32(105,202,145,255),new Color32(100,177,238,255),new Color32(190,130,250,255),new Color32(255,205,96,255)};
    readonly int[] inventory=new int[15], discovery=new int[15];
    readonly bool[] gear=new bool[8];
    readonly string[] equipName={"基礎水肺","進階水肺","初級釣竿","進階釣竿","初級魚叉","進階魚叉","蛙鞋","捕魚網"};
    readonly string[] equipInfo={"60 秒氧氣","100 秒氧氣","遠距拉線・罕見魚","更遠距離・超稀有魚","瞄準投擲・旗魚","更寬命中區・傳說魚","移動速度 +35%","近距追蹤・普通及稀有魚"};
    readonly int[] equipPrice={0,500,150,450,350,800,300,0};
    readonly string[] brothNames={"豚骨","醬油","味噌","雞白湯"};
    readonly string[] toppings={"叉燒","溏心蛋","海苔","蔥花"};
    readonly bool[] topping=new bool[4];
    const int ChickenId=15;
    // Farm channels: pork for char siu, eggs, spring onion, chicken meat.
    readonly int[] farmStock={5,5,5,0};
    readonly float[] farmTimer={-1,-1,-1,-1};
    readonly string[] farmNames={"叉燒原料","雞蛋","蔥","雞肉"};
    readonly string[] farmSites={"豬圈","雞舍・雞蛋","蔥田","雞舍・雞肉"};
    readonly string[] farmActions={"餵養豬隻","餵養母雞","種植蔥苗","餵養雞隻"};
    readonly string[] farmWaiting={"等待餵養","等待餵養","等待播種","等待餵養"};
    readonly string[] farmGrowing={"飼養中","產蛋中","生長中","飼養中"};
    readonly int[] farmCost={20,8,5,15}, farmYield={4,5,5,3}, farmDuration={35,22,18,30}, farmBuy={12,8,5,25};
    float farmSaveClock;
    bool IsProtein(int id){return Edible(id)||id==ChickenId;}
    string ProteinName(int id){return id==ChickenId?"雞肉":Edible(id)?names[id]:"經典";}
    int ProteinStock(int id){return id==ChickenId?farmStock[3]:Edible(id)?inventory[id]:0;}
    int ProteinPrice(int id){return id==ChickenId?farmBuy[3]:Edible(id)?prices[id]:0;}
    void UseProtein(int id){if(id==ChickenId)farmStock[3]--;else if(Edible(id))inventory[id]--;}
    void BuyProtein(int id){if(id==ChickenId)farmStock[3]++;else if(Edible(id))inventory[id]++;}
    int ToppingFarm(int i){return i==0?0:i==1?1:i==3?2:-1;}
    string MissingFarm(int mask){
        for(int i=0;i<4;i++){int f=ToppingFarm(i);if(f>=0&&(mask&(1<<i))!=0&&farmStock[f]<=0)return farmNames[f];}
        return "";
    }
    void ResetFarm(){
        farmStock[0]=farmStock[1]=farmStock[2]=5;farmStock[3]=0;
        for(int i=0;i<4;i++)farmTimer[i]=-1;
        farmSaveClock=0;
    }
    void FarmAction(int i){
        if(farmTimer[i]==0){
            farmStock[i]+=farmYield[i];farmTimer[i]=-1;
            Toast("收穫 "+farmNames[i]+" ×"+farmYield[i]+"，已送到廚房");SaveProgress();
        }else if(farmTimer[i]<0&&coins>=farmCost[i]){
            coins-=farmCost[i];farmTimer[i]=farmDuration[i];
            Toast(farmSites[i]+" 開始生產！");SaveProgress();
        }
    }
    void BuyFarm(int i){
        if(coins<farmBuy[i])return;
        coins-=farmBuy[i];farmStock[i]++;Toast("加購 "+farmNames[i]+" ×1");SaveProgress();
    }
    void TickFarm(float dt){
        if(!sessionStarted||page==ScreenPage.Title)return;
        bool growing=false, finished=false;
        for(int i=0;i<4;i++)if(farmTimer[i]>0){
            farmTimer[i]=Mathf.Max(0,farmTimer[i]-dt);
            growing=true;if(farmTimer[i]==0)finished=true;
        }
        if(growing)farmSaveClock+=dt;
        if(finished||farmSaveClock>=15f){farmSaveClock=0;SaveProgress();}
    }
    bool menuPrepared=false;
    int chefRank, stoves=1, pans=1, missed, serial;
    bool accepting=false, upgradeOpen;
    float arrivalClock;
    readonly string[] chefRanks={"白銀","黃金","白金","鑽石","大師"};
    readonly int[] rankCosts={350,750,1400,2500}, rankMeals={3,8,16,28};
    readonly string[] guestNames={"港口旅人","漁夫","學生","上班族","美食評論家","海洋研究員"};
    class Ticket {
        public int number, guest, broth, fish, mask, dishBroth, dishFish=-1, dishMask=3;
        public float left, duration, age, noodleTime, fryTime, fryRetryDelay;
        public bool prepared, boiling, noodles, frying, flipped, fishReady, fishPaid, fryFailed;
    }
    readonly List<Ticket> tickets=new List<Ticket>();
    Ticket active;
    Color red=new Color32(218,97,82,255);
    int Capacity(){return Mathf.Min(3,Mathf.Max(stoves,pans)+(chefRank>=1?1:0));}
    int Mask(){int m=0;for(int i=0;i<4;i++)if(topping[i])m|=1<<i;return m;}
    string MaskText(int m){string t="";for(int i=0;i<4;i++)if((m&(1<<i))!=0)t+=(t.Length==0?"":"、")+toppings[i];return t.Length==0?"無配料":t;}
    string DishName(int b,int f){return brothNames[b]+ProteinName(f)+"拉麵";}
    void StoreTicket(){
        if(active==null)return;
        active.dishBroth=soup;active.dishFish=selectedFish;active.dishMask=Mask();active.prepared=menuPrepared;
    }
    void SelectTicket(Ticket t){
        StoreTicket();active=t;menuPrepared=t!=null&&t.prepared;
        soup=t!=null?t.dishBroth:0;selectedFish=t!=null?t.dishFish:-1;
        int m=t!=null?t.dishMask:3;for(int i=0;i<4;i++)topping[i]=(m&(1<<i))!=0;
    }
    void ClearTickets(){tickets.Clear();active=null;arrivalClock=0;accepting=false;upgradeOpen=false;}
    void ToggleService(){
        accepting=!accepting;
        if(accepting){arrivalClock=0;Toast("開始營業，歡迎客人光臨！");}
        else Toast(tickets.Count>0?"已停止接單，完成現有訂單即可休息":"店鋪休息中，可以自由前往農場或海港");
    }
    void SpawnTicket(){
        int f=-1;var available=new List<int>();
        for(int i=0;i<15;i++)if(Edible(i)&&inventory[i]>0)available.Add(i);
        if(available.Count>0 && (serial%3!=0 || chefRank>0))f=available[UnityEngine.Random.Range(0,available.Count)];
        else if(coins>=60 && UnityEngine.Random.value<.35f)f=UnityEngine.Random.Range(0,3);
        if(farmStock[3]>0&&serial%3==0)f=ChickenId;
        int mask=chefRank==0?3:(1| (1<<UnityEngine.Random.Range(1,4)));
        if(chefRank>=2)mask|=1<<UnityEngine.Random.Range(1,4);
        if(chefRank>=4)mask=15;
        // Never require an unaffordable topping when there is no stock, so a poor
        // player can still earn money from a simple bowl and recover.
        int budget=coins-(IsProtein(f)&&ProteinStock(f)==0?ProteinPrice(f):0);
        for(int i=0;i<4;i++){int k=ToppingFarm(i);if(k>=0&&(mask&(1<<i))!=0&&farmStock[k]==0){
            if(budget<farmBuy[k])mask&=~(1<<i);else budget-=farmBuy[k];
        }}
        float seconds=chefRank==0?65:chefRank==1?58:chefRank==2?52:chefRank==3?48:45;
        if(f>=0)seconds+=8;
        var t=new Ticket{number=++serial,guest=UnityEngine.Random.Range(0,guestNames.Length),broth=f==ChickenId?3:UnityEngine.Random.Range(0,3),fish=f,mask=mask,duration=seconds,left=seconds};
        tickets.Add(t);if(active==null)SelectTicket(t);
    }
    int NoodleBusy(){int n=0;foreach(var t in tickets)if(t.boiling)n++;return n;}
    int FryBusy(){int n=0;foreach(var t in tickets)if(t.frying)n++;return n;}
    float NoodleMin(){return 4f-chefRank*.25f;}
    float NoodleMax(){return 8f+chefRank*.45f;}
    float FryMin(){return 3f-chefRank*.15f;}
    float FryMax(){return 6.5f+chefRank*.4f;}
    bool ExactRecipe(Ticket t){return t!=null&&t.prepared&&t.dishBroth==t.broth&&t.dishFish==t.fish&&t.dishMask==t.mask;}
    void RemoveTicket(Ticket t){
        bool current=t==active;tickets.Remove(t);
        if(current){active=null;SelectTicket(tickets.Count>0?tickets[0]:null);}
        arrivalClock=1.8f;
    }
    void TickKitchen(float dt){
        if(upgradeOpen)return;
        for(int i=tickets.Count-1;i>=0;i--){
            var t=tickets[i];t.left-=dt;t.age+=dt;t.fryRetryDelay=Mathf.Max(0,t.fryRetryDelay-dt);
            if(t.boiling)t.noodleTime+=dt;
            if(t.frying){
                t.fryTime+=dt;
                // A burnt fish releases the station immediately, even on another order.
                if(t.fryTime>FryMax()) BurnFish(t);
            }
            if(t.left<=0){
                int penalty=Mathf.Min(coins,25+chefRank*10);coins-=penalty;missed++;
                bool editing=t==active&&page==ScreenPage.Menu;
                RemoveTicket(t);Toast("客人等太久離開！－"+penalty+" 金幣");SaveProgress();
                if(editing){Go(ScreenPage.Restaurant);return;}
            }
        }
        if(page==ScreenPage.Restaurant&&accepting&&tickets.Count<Capacity()){
            arrivalClock-=dt;if(arrivalClock<=0){SpawnTicket();arrivalClock=5f;}
        }
    }
    void NoodleAction(){
        if(active==null)return;var t=active;
        if(t.boiling){bool good=t.noodleTime>=NoodleMin()&&t.noodleTime<=NoodleMax();t.boiling=false;t.noodles=good;
            Toast(good?"麵條完成！": "麵條未熟或過熟，請重新煮麵");}
        else if(!t.noodles&&NoodleBusy()<stoves){t.boiling=true;t.noodleTime=0;}
    }
    void BurnFish(Ticket t){
        // This fish was charged at start, so failure must not charge it again.
        t.frying=false;t.flipped=false;t.fishPaid=false;t.fishReady=false;
        t.fryTime=0;t.fryFailed=true;t.fryRetryDelay=.65f;
        Toast("訂單 #"+t.number+" 主料過熟！煎台已清空");
    }
    void FryAction(){
        if(active==null)return;var t=active;StoreTicket();
        if(!IsProtein(t.fish)||t.fishReady||t.fryRetryDelay>0)return;
        if(t.frying){
            if(t.fryTime<FryMin()){
                Toast("還沒煎熟！等金色指標進入綠色區再操作");
                return;
            }
            if(t.fryTime>FryMax()){BurnFish(t);return;}
            if(!t.flipped){t.flipped=true;t.fryTime=0;Toast("翻面成功！再煎另一面");}
            else{t.frying=false;t.fishReady=true;t.fryFailed=false;Toast("主料煎好！煎台已釋放");}
            return;
        }
        if(!ExactRecipe(t)||ProteinStock(t.fish)<=0){
            // Take the player directly to the corrective action, instead of a silent disabled button.
            Toast(!ExactRecipe(t)?"請確認客人指定的湯底、配料和主料":"指定主料庫存不足，請加購");
            Go(ScreenPage.Menu);return;
        }
        if(FryBusy()>=pans){Toast("煎台使用中，請先處理其他訂單");return;}
        UseProtein(t.fish);t.fishPaid=true;t.frying=true;t.flipped=false;t.fryTime=0;t.fryFailed=false;
        SaveProgress();
    }
    void TrainChef(){
        if(chefRank>=4)return;
        int cost=rankCosts[chefRank];if(coins<cost||sold<rankMeals[chefRank])return;
        coins-=cost;chefRank++;Toast("廚師升級："+chefRanks[chefRank]);SaveProgress();
    }
    void BuyStation(bool stove){
        int n=stove?stoves:pans,cost=(stove?250:300)*n;
        if(n>=3||coins<cost)return;coins-=cost;if(stove)stoves++;else pans++;
        Toast("廚房擴充完成！");SaveProgress();
    }
    int coins=120, caught, selectedFish=-1, soup=0, capture=-1, order=0, sold;
    bool newCatch, pendingReturn; float oxygen, maxOxygen=60, eventClock, timeInDive;
    bool specialSpawned;
    Vector2 diver, heading=Vector2.right;
    int tool=7;
    class Fish { public int id; public Vector2 pos; public float speed, seed; public int dir; }
    readonly List<Fish> fish=new List<Fish>();
    // A catch is awarded only after the equipped tool's challenge succeeds.
    Fish fightTarget;
    int fightTool, fightHits, fightMisses, fightRequired;
    float fightElapsed, fightLimit, fightProgress, tension, overload, fightCenter, hitCooldown;
    bool netTracking;
    readonly Color safeGreen=new Color32(91,201,145,255);
    void Awake(){
        Application.targetFrameRate=60;
        if(Camera.main==null){var cameraObject=new GameObject("2D Camera");cameraObject.tag="MainCamera";
            var cam=cameraObject.AddComponent<Camera>();cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cameraObject.transform.position=new Vector3(0,0,-10);}

        sea=Load("01_Diving",false); kitchen=Load("02_RamenShop",false);shop=Load("04_EquipmentShop",false);
        fishAtlas=Load("Fish_Diver_Atlas",true);foodAtlas=Load("Ramen_Ingredients_Atlas",false);gearAtlas=Load("Equipment_Tools_Atlas",false);
        font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft JhengHei","PingFang TC","Noto Sans CJK TC","Arial Unicode MS","Arial"},32);
        if(font==null) font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        gear[0]=gear[7]=true;
        topping[0]=topping[1]=true;
        recipeUnlocked[0]=true;
        smoothFish=PlayerPrefs.GetInt("DeepSeaRamen.SmoothFish",0)!=0;
        ApplyImageQuality();
        hasSave=ValidSave(SavePath)!=null || ValidSave(SavePath+".bak")!=null;
    }
    void ApplyImageQuality(){if(fishAtlas)fishAtlas.filterMode=smoothFish?FilterMode.Bilinear:FilterMode.Point;}
    static int ReadInt(string json,string key){
        Match m=Regex.Match(json,"\\\""+Regex.Escape(key)+"\\\"\\s*:\\s*(-?\\d+)\\s*(?:[,}])");
        if(!m.Success||!int.TryParse(m.Groups[1].Value,out int value))throw new FormatException(key);
        return value;
    }
    static string[] ReadArray(string json,string key){
        Match m=Regex.Match(json,"\\\""+Regex.Escape(key)+"\\\"\\s*:\\s*\\[([^\\]]*)\\]");
        if(!m.Success)throw new FormatException(key);
        return m.Groups[1].Value.Split(',');
    }
    static int[] ReadInts(string json,string key){return Array.ConvertAll(ReadArray(json,key),v=>int.Parse(v.Trim()));}
    static bool[] ReadBools(string json,string key){return Array.ConvertAll(ReadArray(json,key),v=>bool.Parse(v.Trim()));}
    static SaveData DecodeSave(string json){
        var d=new SaveData{version=ReadInt(json,"version"),coins=ReadInt(json,"coins"),sold=ReadInt(json,"sold"),
            order=ReadInt(json,"order"),tool=ReadInt(json,"tool"),inventory=ReadInts(json,"inventory"),
            discovery=ReadInts(json,"discovery"),gear=ReadBools(json,"gear"),recipes=ReadBools(json,"recipes")};
        if(d.version>=3){d.chefRank=ReadInt(json,"chefRank");d.stoves=ReadInt(json,"stoves");d.pans=ReadInt(json,"pans");d.missed=ReadInt(json,"missed");}
        if(d.version>=4){d.farmStock=ReadInts(json,"farmStock");d.farmRemaining=ReadInts(json,"farmRemaining");}
        return d;
    }
    static string EncodeSave(SaveData d){
        return "{\n\"farmStock\":["+string.Join(",",d.farmStock)+"],\n\"farmRemaining\":["+string.Join(",",d.farmRemaining)+"],\n\"chefRank\":"+d.chefRank+",\n\"stoves\":"+d.stoves+",\n\"pans\":"+d.pans+",\n\"missed\":"+d.missed+",\n\"version\":"+d.version+",\n\"coins\":"+d.coins+",\n\"sold\":"+d.sold+
            ",\n\"order\":"+d.order+",\n\"tool\":"+d.tool+",\n\"inventory\":["+string.Join(",",d.inventory)+
            "],\n\"discovery\":["+string.Join(",",d.discovery)+"],\n\"gear\":["+string.Join(",",Array.ConvertAll(d.gear,b=>b?"true":"false"))+
            "],\n\"recipes\":["+string.Join(",",Array.ConvertAll(d.recipes,b=>b?"true":"false"))+"]\n}";
    }
    SaveData ValidSave(string path){
        try{
            if(!File.Exists(path))return null;
            var d=DecodeSave(File.ReadAllText(path));
            if(d==null||(d.version!=2&&d.version!=3&&d.version!=SaveVersion)||d.coins<0||d.sold<0||d.chefRank<0||d.chefRank>4||d.stoves<1||d.stoves>3||d.pans<1||d.pans>3||d.missed<0||
               d.inventory==null||d.inventory.Length!=15||d.discovery==null||d.discovery.Length!=15||
               d.gear==null||d.gear.Length!=8||d.recipes==null||d.recipes.Length!=(d.version>=4?17:16))return null;
            if(d.version>=4){if(d.farmStock==null||d.farmStock.Length!=4||d.farmRemaining==null||d.farmRemaining.Length!=4)return null;
                for(int i=0;i<4;i++)if(d.farmStock[i]<0||d.farmRemaining[i]<-1||d.farmRemaining[i]>farmDuration[i])return null;}
            for(int i=0;i<15;i++)if(d.inventory[i]<0||d.discovery[i]<0)return null;
            return d;
        }catch(Exception){return null;}
    }
    bool LoadProgress(){
        var d=ValidSave(SavePath)??ValidSave(SavePath+".bak");
        if(d==null){saveMessage="找不到有效存檔，請開始新遊戲。";hasSave=false;return false;}
        coins=d.coins;sold=d.sold;order=Mathf.Clamp(d.order,0,2);chefRank=d.chefRank;stoves=d.stoves;pans=d.pans;missed=d.missed;
        Array.Copy(d.inventory,inventory,15);Array.Copy(d.discovery,discovery,15);
        Array.Copy(d.gear,gear,8);Array.Clear(recipeUnlocked,0,recipeUnlocked.Length);Array.Copy(d.recipes,recipeUnlocked,d.recipes.Length);
        ResetFarm();if(d.version>=4){Array.Copy(d.farmStock,farmStock,4);for(int i=0;i<4;i++)farmTimer[i]=d.farmRemaining[i];}
        gear[0]=gear[7]=true;recipeUnlocked[0]=true;
        tool=d.tool>=2&&d.tool<8&&d.tool!=6&&gear[d.tool]?d.tool:7;
        sessionStarted=true;ClearTickets();ResetMeal();return true;
    }
    void ResetMeal(){
        menuPrepared=false;
        capture=-1;fightTarget=null;caught=0;selectedFish=-1;soup=0;topping[0]=topping[1]=true;topping[2]=topping[3]=false;
    }
    void NewGame(){
        coins=120;sold=0;order=0;tool=7;chefRank=missed=serial=0;stoves=pans=1;ClearTickets();ResetFarm();
        Array.Clear(inventory,0,inventory.Length);Array.Clear(discovery,0,discovery.Length);
        Array.Clear(gear,0,gear.Length);Array.Clear(recipeUnlocked,0,recipeUnlocked.Length);
        gear[0]=gear[7]=true;recipeUnlocked[0]=true;ResetMeal();
        sessionStarted=true;confirmNew=false;SaveProgress();Go(ScreenPage.Diving);
    }
    void SaveProgress(){
        if(!sessionStarted)return;
        try {
            Directory.CreateDirectory(Application.persistentDataPath);
            var d=new SaveData{coins=coins,sold=sold,order=order,tool=tool,inventory=inventory,discovery=discovery,gear=gear,recipes=recipeUnlocked,chefRank=chefRank,stoves=stoves,pans=pans,missed=missed,farmStock=farmStock,farmRemaining=Array.ConvertAll(farmTimer,v=>Mathf.CeilToInt(v))};
            string path=SavePath,tmp=path+".tmp",backup=path+".bak";
            File.WriteAllText(tmp,EncodeSave(d));
            // Preserve an older valid copy; never back up a corrupt primary.
            if(File.Exists(path)){
                if(ValidSave(path)!=null){File.Copy(path,backup,true);}
                try{File.Replace(tmp,path,null);}
                catch(PlatformNotSupportedException){File.Copy(tmp,path,true);File.Delete(tmp);}
            }else File.Move(tmp,path);
            hasSave=true;saveMessage="";
        }catch(Exception e){saveMessage="存檔失敗，請確認磁碟空間。";Debug.LogWarning("DeepSeaRamen save: "+e.Message);}
    }
    void OnApplicationQuit(){SaveProgress();}
    void OnApplicationPause(bool paused){if(paused)SaveProgress();}
    void OnDisable(){SaveProgress();}
    void PrepareSeafood(){
        seafoodOrder.Clear();
        int requested=active!=null?active.fish:-1;
        if(IsProtein(requested))seafoodOrder.Add(requested);
        if(requested!=ChickenId)seafoodOrder.Add(ChickenId);
        for(int i=0;i<15;i++)if(i!=requested&&Edible(i)&&inventory[i]>0)seafoodOrder.Add(i);
        for(int i=0;i<15;i++)if(i!=requested&&Edible(i)&&inventory[i]==0)seafoodOrder.Add(i);
        seafoodPage=0;
    }

    Texture2D Load(string n,bool pixel){
        var t=Resources.Load<Texture2D>("Art/"+n);
        if(t!=null) {t.filterMode=pixel?FilterMode.Point:FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;}
        return t;
    }
    void StartDive(){
        caught=0;capture=-1;fightTarget=null;pendingReturn=false;specialSpawned=false;
        maxOxygen=gear[1]?100:60;oxygen=maxOxygen;timeInDive=0;eventClock=UnityEngine.Random.Range(12f,25f);diver=new Vector2(460,380);
        fish.Clear();for(int i=0;i<12;i++) Spawn();
    }
    void Spawn(int forced=-1){
        int id=forced;
        if(id<0){
            float roll=UnityEngine.Random.value;
            int[] common={0,1,2,6,14}, uncommon={3,4,5,7,8}, rare={9,10,11,12};
            int[] group=roll<.68f?common:roll<.94f?uncommon:rare;
            id=group[UnityEngine.Random.Range(0,group.Length)];
        }
        int d=UnityEngine.Random.value<.5f?1:-1;
        fish.Add(new Fish{id=id,pos=new Vector2(UnityEngine.Random.Range(65,890),UnityEngine.Random.Range(145,590)),speed= id==13?65:UnityEngine.Random.Range(32,105),seed=UnityEngine.Random.Range(0f,6f),dir=d});
    }
    void Update(){
        float dt=Time.unscaledDeltaTime;
        TickFarm(dt);
        noticeTime=Mathf.Max(0,noticeTime-dt);
        if(phase!=0){
            phaseTime+=dt;
            if(phase==1){fade=Mathf.SmoothStep(0,1,phaseTime/.23f); if(phaseTime>=.23f){
                page=next;if(page==ScreenPage.Diving)StartDive();phase=2;phaseTime=0;fade=1;
            }}else {fade=1-Mathf.SmoothStep(0,1,phaseTime/.28f);if(phaseTime>=.28f){phase=0;fade=0;}}
            return;
        }
        if(page==ScreenPage.Diving && capture<0){
            oxygen=Mathf.Max(0,oxygen-dt);timeInDive+=dt;
            if(oxygen<=0){fightTarget=null;Toast("氧氣已用完，帶著現有漁獲返回拉麵店");Go(ScreenPage.Restaurant);return;}
            if(fightTarget!=null){TickCatch(dt);return;}
            float x=0,y=0;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))x--;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))x++;
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))y--;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))y++;
            var v=new Vector2(x,y);
            if(v.sqrMagnitude>0){diver+=v.normalized*dt*(gear[6]?243:180);if(x!=0)heading.x=x;}
            diver.x=Mathf.Clamp(diver.x,55,900);diver.y=Mathf.Clamp(diver.y,125,625);
            foreach(var f in fish){f.pos.x+=f.dir*f.speed*dt;f.pos.y+=Mathf.Sin(timeInDive*1.8f+f.seed)*9*dt;
                if(f.pos.x>900){f.pos.x=900;f.dir=-1;} if(f.pos.x<55){f.pos.x=55;f.dir=1;}
                f.pos.y=Mathf.Clamp(f.pos.y,135,625);
            }
            if(!specialSpawned && timeInDive>eventClock){specialSpawned=true;Spawn(13);Toast("海底出現神秘生物的影子……");}
        }
        if(page==ScreenPage.Restaurant||page==ScreenPage.Menu)TickKitchen(dt);
    }
    void Go(ScreenPage p){
        if(phase!=0||page==p)return;
        if(p==ScreenPage.Menu){if(active==null)return;PrepareSeafood();}
        // Returning from the recipe editor is part of the same service session.
        // Travel, fresh games and loading a save never reopen the shop automatically.
        if(page==ScreenPage.Restaurant&&p!=ScreenPage.Menu){
            if(tickets.Count>0){Toast("請先完成目前的訂單");return;}
            accepting=false;arrivalClock=0;
        }
        if(p==ScreenPage.Restaurant&&page!=ScreenPage.Menu){accepting=false;arrivalClock=0;}
        SaveProgress();next=p;phase=1;phaseTime=0;fade=0;
    }
    void Toast(string msg){notice=msg;noticeTime=3.1f;}
    float Reach(){return tool==3?360:tool==2?300:tool==5?315:tool==4?270:240;}
    bool CanCatch(int id){
        if(id==12||id==13)return tool==5;
        if(id==11)return tool==4||tool==5;
        if(tool==7)return rarity[id]<=1;
        if(tool==2)return rarity[id]<=2;
        return true;
    }
    string CatchRequirement(int id){
        if(id==12||id==13)return "需要進階魚叉才能捕獲";
        if(id==11)return "需要魚叉才能捕獲旗魚";
        if(rarity[id]>=3)return "需要進階釣竿或魚叉";
        return "需要釣竿或魚叉";
    }
    bool IsNet(){return fightTool==7;}
    bool IsRod(){return fightTool==2||fightTool==3;}
    bool Advanced(){return fightTool==3||fightTool==5;}
    void Catch(Fish f){
        if(capture>=0||fightTarget!=null||phase!=0)return;
        if(Vector2.Distance(diver,f.pos)>Reach()){Toast("距離太遠，先游近一些！");return;}
        if(!CanCatch(f.id)){Toast(names[f.id]+"："+CatchRequirement(f.id));return;}
        fightTarget=f;fightTool=tool;fightElapsed=0;fightProgress=0;tension=.35f;overload=0;
        fightHits=0;fightMisses=0;hitCooldown=0;netTracking=false;
        fightCenter=UnityEngine.Random.Range(.39f,.65f);
        fightRequired=f.id==13?3:f.id==12?3:f.id==11?2:rarity[f.id]>=2?2:1;
        if(fightTool==5&&f.id!=11&&f.id!=12&&f.id!=13)fightRequired=1;
        fightLimit=IsNet()?8f:IsRod()?12f:15f;
        noticeTime=0;
    }
    Vector2 GameMouse(){
        float scale=Mathf.Min(Screen.width/W,Screen.height/H);
        Vector3 m=Input.mousePosition;
        return new Vector2((m.x-(Screen.width-W*scale)/2)/scale,
            (Screen.height-m.y-(Screen.height-H*scale)/2)/scale);
    }
    Vector2 NetPosition(){
        float speed=1.55f+rarity[fightTarget.id]*.45f;
        return new Vector2(640+225*Mathf.Sin(fightElapsed*speed+fightTarget.seed),
            331+42*Mathf.Sin(fightElapsed*speed*1.7f+fightTarget.seed*.8f));
    }
    float NetRadius(){return rarity[fightTarget.id]==0?63f:54f;}
    float RodLow(){return Advanced() ? .25f:.35f;}
    float RodHigh(){return Advanced() ? .80f:.70f;}
    float SpearMarker(){
        float speed=(Advanced() ? .65f:.85f)+rarity[fightTarget.id]*.13f;
        return Mathf.PingPong(.10f+fightElapsed*speed,1f);
    }
    float SpearHalf(){return Advanced() ? .145f:.085f;}
    void TickCatch(float dt){
        if(fightTarget==null)return;
        fightElapsed+=dt;hitCooldown=Mathf.Max(0,hitCooldown-dt);
        if(fightElapsed>=fightLimit){FailCatch("捕獲逾時，魚逃走了！");return;}
        if(Input.GetKeyDown(KeyCode.Escape)){FailCatch("放棄捕獲，魚游走了");return;}
        bool hold=Input.GetKey(KeyCode.Space)||Input.GetMouseButton(0);
        if(IsNet()){
            netTracking=hold&&Vector2.Distance(GameMouse(),NetPosition())<=NetRadius();
            float need=1.25f+rarity[fightTarget.id]*.55f;
            fightProgress=Mathf.Clamp01(fightProgress+(netTracking?dt/need:-dt*.14f));
            if(fightProgress>=1)FinishCatch();
        }else if(IsRod()){
            float pull=(Advanced() ? .42f:.54f)+rarity[fightTarget.id]*.035f;
            tension=Mathf.Clamp01(tension+dt*((hold?pull:-.35f)+.12f*Mathf.Sin(fightElapsed*5f+fightTarget.seed)));
            bool good=tension>=RodLow()&&tension<=RodHigh();
            float need=(Advanced()?2.1f:2.7f)+rarity[fightTarget.id]*.42f;
            fightProgress=Mathf.Clamp01(fightProgress+dt*(good?1f/need:-.10f));
            overload=tension>.94f?overload+dt:Mathf.Max(0,overload-dt*2f);
            if(overload>.35f){FailCatch("魚線拉得太緊，斷線了！");return;}
            if(fightProgress>=1)FinishCatch();
        }else if(Input.GetKeyDown(KeyCode.Space))ThrowSpear();
    }
    void ThrowSpear(){
        if(fightTarget==null||IsNet()||IsRod()||hitCooldown>0||phase!=0)return;
        hitCooldown=.24f;
        if(Mathf.Abs(SpearMarker()-fightCenter)<=SpearHalf()){
            fightHits++;
            if(fightHits>=fightRequired){FinishCatch();return;}
            fightCenter=UnityEngine.Random.Range(.30f,.70f);
            Toast("命中！再接再厲");
        }else{
            fightMisses++;
            if(fightMisses>=(Advanced()?3:2)){FailCatch("魚叉未命中，魚逃走了！");return;}
            Toast("未命中，等準星進入綠色區域");
        }
    }
    void FailCatch(string message){
        Fish f=fightTarget;fightTarget=null;netTracking=false;
        if(f!=null&&fish.Remove(f))Spawn();
        Toast(message);
    }
    void FinishCatch(){
        Fish f=fightTarget;fightTarget=null;
        if(f==null||!fish.Remove(f))return;
        capture=f.id;newCatch=discovery[f.id]==0;discovery[f.id]++;caught++;
        if(f.id==13||f.id==12)coins+=prices[f.id];else inventory[f.id]++;
        Spawn();pendingReturn=caught>=5;SaveProgress();
    }
    void FightBar(Rect r,float value,Color fill){
        Box(r,dark);Box(R(r.x,r.y,r.width*Mathf.Clamp01(value),r.height),fill);
    }
    void AimBar(Rect r,float low,float high,float value){
        Box(r,dark);Box(R(r.x+r.width*low,r.y,r.width*(high-low),r.height),new Color32(52,119,88,255));
        Box(R(r.x+r.width*Mathf.Clamp01(value)-3,r.y-5,6,r.height+10),gold);
    }
    void DrawCatchChallenge(){
        if(fightTarget==null)return;
        int id=fightTarget.id;
        Box(R(0,0,W,H),new Color(0,0,0,.67f));
        Frame(R(304,100,672,502),navy,rankColors[rarity[id]]);
        Label(R(334,111,612,38),equipName[fightTool]+"  /  "+(IsNet()?"追蹤捕捉":IsRod()?"拉線挑戰":"瞄準投擲"),28,gold,TextAnchor.MiddleCenter,true);
        Label(R(332,151,470,30),names[id]+"  ・  "+ranks[rarity[id]],20,rankColors[rarity[id]]);
        Label(R(795,151,153,30),"氧氣 "+Mathf.CeilToInt(oxygen)+" 秒",17,oxygen<12?red:teal,TextAnchor.MiddleRight);
        FightBar(R(334,188,612,8),1-fightElapsed/fightLimit,teal);
        Label(R(334,195,612,24),"捕獲剩餘 "+Mathf.CeilToInt(Mathf.Max(0,fightLimit-fightElapsed))+" 秒",16,ink,TextAnchor.MiddleCenter);
        if(IsNet()){
            Label(R(334,219,612,28),"按住滑鼠左鍵，跟著游動的魚移動！",20,ink,TextAnchor.MiddleCenter,true);
            Frame(R(334,249,612,170),panel,teal);
            Vector2 pt=NetPosition();float d=NetRadius()*2;
            Frame(R(pt.x-d/2,pt.y-d*.36f,d,d*.72f),netTracking?new Color32(33,106,94,255):navy,netTracking?safeGreen:gold);
            Atlas(fishAtlas,id,4,4,R(pt.x-58,pt.y-40,116,80),Mathf.Cos(fightElapsed*(1.55f+rarity[id]*.45f)+fightTarget.seed)<0);
            Vector2 m=GameMouse();
            if(R(334,249,612,170).Contains(m)){
                Box(R(m.x-10,m.y-1,20,2),ink);Box(R(m.x-1,m.y-10,2,20),ink);
            }
            Label(R(334,426,612,28),netTracking?"捕捉中！保持追蹤":"移到魚身上並按住左鍵（或空白鍵）",19,netTracking?safeGreen:ink,TextAnchor.MiddleCenter);
        }else if(IsRod()){
            Label(R(334,219,612,30),"按住拉緊／放開鬆線，讓指針保持在綠色區域",19,ink,TextAnchor.MiddleCenter,true);
            Atlas(fishAtlas,id,4,4,R(536,251,208,99));
            Label(R(356,353,568,26),tension>.94f?"危險！快放開！":tension<RodLow()?"魚線太鬆，按住拉線":tension>RodHigh()?"魚線太緊，放開一些":"張力適中！",21,tension>.94f?red:tension>=RodLow()&&tension<=RodHigh()?safeGreen:gold,TextAnchor.MiddleCenter,true);
            AimBar(R(356,388,568,28),RodLow(),RodHigh(),tension);
            Label(R(356,420,568,25),"鬆線                                     拉緊",16,ink,TextAnchor.MiddleCenter);
            Label(R(334,449,612,25),"操作：空白鍵或滑鼠左鍵（按住／放開）",18,teal,TextAnchor.MiddleCenter);
        }else{
            Label(R(334,219,612,28),"等金色指針進入綠區，再投擲魚叉！",20,ink,TextAnchor.MiddleCenter,true);
            Atlas(fishAtlas,id,4,4,R(520,250,240,101));
            AimBar(R(356,361,568,30),fightCenter-SpearHalf(),fightCenter+SpearHalf(),SpearMarker());
            Label(R(356,393,568,27),"命中 "+fightHits+" / "+fightRequired+"    失誤 "+fightMisses+" / "+(Advanced()?3:2),19,ink,TextAnchor.MiddleCenter);
            if(Button(R(505,427,270,43),"投擲魚叉（空白鍵）",panel,hitCooldown<=0))ThrowSpear();
            if(fightTarget==null)return;
        }
        float progress=IsNet()||IsRod()?fightProgress:(float)fightHits/fightRequired;
        Label(R(334,478,612,29),"捕獲進度  "+Mathf.RoundToInt(progress*100)+"%",20,ink,TextAnchor.MiddleCenter,true);
        FightBar(R(350,513,580,14),progress,safeGreen);
        if(Button(R(506,545,268,40),"放棄捕獲（Esc）",panel))FailCatch("放棄捕獲，魚游走了");
    }
    bool Edible(int i){return i>=0&&i<15&&i!=12&&i!=13;}
    int FoodFor(int i){return i==6?10:i==7?12:(i==8||i==9)?11:i==3?13:9;}
    int Value(){return 80+Array.FindAll(topping,x=>x).Length*10+(IsProtein(selectedFish)?ProteinPrice(selectedFish)+40:0)+(soup==3?15:0);}
    void Serve(){
        if(active==null)return;StoreTicket();var t=active;
        if(!ExactRecipe(t)){Toast("請依照客人訂單選擇正確湯底、配料與主料");return;}
        if(!t.noodles){Toast("請先完成煮麵");return;}
        if(IsProtein(t.fish)&&!t.fishReady){Toast("主料需要煎好兩面才可以出餐");return;}
        string missing=MissingFarm(t.mask);
        if(missing!=""){Toast(missing+" 庫存不足，請到料理選單加購");Go(ScreenPage.Menu);return;}
        for(int i=0;i<4;i++){int f=ToppingFarm(i);if(f>=0&&(t.mask&(1<<i))!=0)farmStock[f]--;}
        int earnings=Value()+25+chefRank*15+Mathf.RoundToInt(t.left/t.duration*30);
        int recipe=IsProtein(t.fish)?t.fish+1:0;bool unlocked=!recipeUnlocked[recipe];
        recipeUnlocked[recipe]=true;coins+=earnings;sold++;
        RemoveTicket(t);Toast("出餐成功！+"+earnings+" 金幣"+(unlocked?"｜新食譜！":""));SaveProgress();
    }
    Rect R(float x,float y,float w,float h){return new Rect(x,y,w,h);}
    GUIStyle Style(int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft,bool bold=false){
        string key=size+":"+color+":"+anchor+":"+bold;
        if(!styles.TryGetValue(key,out GUIStyle s)){s=new GUIStyle(GUI.skin.label);s.font=font;s.fontSize=size;s.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;s.alignment=anchor;s.normal.textColor=color;s.padding=new RectOffset(0,0,0,0);s.wordWrap=false;styles[key]=s;}
        return s;
    }
    void Box(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
    void Frame(Rect r,Color c,Color edge){
        Box(new Rect(r.x+2,r.y+3,r.width,r.height),new Color(0,0,0,.38f));
        Box(r,edge);Box(new Rect(r.x+1.5f,r.y+1.5f,r.width-3,r.height-3),c);
    }
    void Label(Rect r,string s,int size=24,Color? color=null,TextAnchor a=TextAnchor.MiddleLeft,bool bold=false){
        // Render font glyphs at physical Game-view pixel size, not enlarged low-resolution labels.
        Matrix4x4 m=GUI.matrix;
        Vector3 tl=m.MultiplyPoint3x4(new Vector3(r.x,r.y,0));
        Vector3 br=m.MultiplyPoint3x4(new Vector3(r.xMax,r.yMax,0));
        float factor=Mathf.Max(.1f,(br.x-tl.x)/Mathf.Max(1,r.width));
        GUI.matrix=Matrix4x4.identity;
        GUI.Label(new Rect(Mathf.Round(tl.x),Mathf.Round(tl.y),Mathf.Round(br.x-tl.x),Mathf.Round(br.y-tl.y)),
            s,Style(Mathf.Max(8,Mathf.RoundToInt(size*factor)),color??ink,a,bold));
        GUI.matrix=m;
    }
    bool Button(Rect r,string s,Color? color=null,bool enabled=true){
        bool over=r.Contains(Event.current.mousePosition);
        Color fill=color??panel; if(!enabled)fill=new Color32(53,65,70,255);else if(over)fill=Color.Lerp(fill,Color.white,.15f);
        Frame(r,fill,enabled?gold:new Color32(91,107,111,255));
        Label(r,s,20,enabled?ink:new Color32(158,168,171,255),TextAnchor.MiddleCenter,true);
        bool prev=GUI.enabled;GUI.enabled=prev&&enabled&&phase==0;bool click=GUI.Button(r,GUIContent.none,GUIStyle.none);GUI.enabled=prev;return click;
    }
    void Atlas(Texture2D tex,int id,int cols,int rows,Rect dest,bool flip=false){
        if(!tex)return;
        int x=id%cols,y=id/cols;
        Rect uv=new Rect((float)x/cols,1f-(float)(y+1)/rows,1f/cols,1f/rows);
        float aspect=(tex.width/(float)cols)/(tex.height/(float)rows);
        float w=dest.width,h=w/aspect;if(h>dest.height){h=dest.height;w=h*aspect;}
        Rect target=new Rect(dest.center.x-w/2,dest.center.y-h/2,w,h);
        if(flip){uv.x+=uv.width;uv.width=-uv.width;}
        GUI.DrawTextureWithTexCoords(target,tex,uv,true);
    }
    void Background(Texture2D t){Box(R(0,0,W,H),navy);if(t)GUI.DrawTexture(R(0,0,W,H),t,ScaleMode.StretchToFill);}
    void Top(string title,string sub){Frame(R(16,14,1248,72),navy,gold);Label(R(36,18,500,37),title,30,ink,TextAnchor.MiddleLeft,true);Label(R(38,54,700,22),sub,15,new Color32(171,211,208,255));Label(R(965,25,275,45),"金幣  "+coins,29,gold,TextAnchor.MiddleRight,true);}
    void OnGUI(){
        float scale=Mathf.Min(UnityEngine.Screen.width/W,UnityEngine.Screen.height/H);
        var old=GUI.matrix;
        GUI.matrix=Matrix4x4.identity;Box(new Rect(0,0,UnityEngine.Screen.width,UnityEngine.Screen.height),Color.black);
        GUI.matrix=Matrix4x4.TRS(new Vector3((UnityEngine.Screen.width-W*scale)/2,(UnityEngine.Screen.height-H*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
        switch(page){case ScreenPage.Title:DrawTitle();break;case ScreenPage.Diving:DrawDive();break;case ScreenPage.Restaurant:DrawRestaurant();break;case ScreenPage.Menu:DrawMenu();break;case ScreenPage.Equipment:DrawEquipment();break;case ScreenPage.Farm:DrawFarm();break;}
        if(noticeTime>0 && capture<0){Frame(R(270,610,740,35),navy,teal);Label(R(280,610,720,35),notice,18,ink,TextAnchor.MiddleCenter,true);}
        if(saveMessage!="" && page!=ScreenPage.Title){Label(R(412,687,460,25),saveMessage,15,Color.red,TextAnchor.MiddleCenter);}
        if(fade>0){Box(R(0,0,W,H),new Color(0.025f,0.055f,0.08f,fade));}
        GUI.matrix=old;
    }
    void DrawTitle(){
        Background(kitchen);
        Box(R(0,0,W,H),new Color(.025f,.07f,.09f,.62f));
        Frame(R(363,98,554,522),navy,gold);
        Label(R(393,138,494,68),"深海拉麵屋",48,ink,TextAnchor.MiddleCenter,true);
        Label(R(393,207,494,32),"DEEP SEA RAMEN",21,gold,TextAnchor.MiddleCenter,true);
        if(Button(R(430,280,420,56),"繼續遊戲",new Color32(36,102,89,255),hasSave&&!confirmNew)){
            if(LoadProgress())Go(ScreenPage.Restaurant);
        }
        if(Button(R(430,349,420,56),"開始新遊戲",panel,!confirmNew)){
            if(hasSave)confirmNew=true;else NewGame();
        }
        if(Button(R(430,418,420,50),smoothFish?"魚類畫質：平滑":"魚類畫質：像素",panel,!confirmNew)){
            smoothFish=!smoothFish;ApplyImageQuality();PlayerPrefs.SetInt("DeepSeaRamen.SmoothFish",smoothFish?1:0);PlayerPrefs.Save();
        }
        if(Button(R(430,479,420,50),"離開遊戲",panel,!confirmNew)){
            SaveProgress();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        if(saveMessage!="")Label(R(393,550,494,36),saveMessage,16,teal,TextAnchor.MiddleCenter);
        if(confirmNew){
            Box(R(0,0,W,H),new Color(0,0,0,.65f));
            Frame(R(390,247,500,230),navy,gold);
            Label(R(410,269,460,41),"開始新遊戲？",28,gold,TextAnchor.MiddleCenter,true);
            Label(R(410,315,460,38),"這將取代目前的進度。",19,ink,TextAnchor.MiddleCenter);
            if(Button(R(420,390,205,52),"取消"))confirmNew=false;
            if(Button(R(646,390,215,52),"確定重開",new Color32(113,57,46,255)))NewGame();
        }
    }
    void DrawDive(){
        Background(sea);
        var prev=GUI.enabled;GUI.enabled=prev&&capture<0&&fightTarget==null;
        // draw fish first, then handle a single hit to avoid modifying a collection during iteration
        Fish hit=null;
        foreach(var f in fish){
            float width=f.id==13?220:f.id==12?145:100;
            Rect r=R(f.pos.x-width/2,f.pos.y-width*.36f,width,width*.72f);
            Atlas(fishAtlas,f.id,4,4,r,f.dir<0);
            if(r.Contains(Event.current.mousePosition)&&capture<0&&fightTarget==null){
                Box(R(r.x,r.y+r.height-3,r.width,2),Vector2.Distance(diver,f.pos)<Reach()&&CanCatch(f.id)?teal:gold);
            }
            if(GUI.Button(r,GUIContent.none,GUIStyle.none)&&phase==0)hit=f;
        }
        if(hit!=null)Catch(hit);
        Atlas(fishAtlas,15,4,4,R(diver.x-62,diver.y-43,124,86),heading.x<0);
        // tiny rising pixel bubbles for swimmer
        for(int j=0;j<5;j++){float b=(timeInDive*28+j*18)%85;Box(R(diver.x+18+j%2*7,diver.y-30-b,4,4),new Color(.65f,.9f,1,1-b/105));}
        Top("深海拉麵屋  /  海底潛水","WASD / 方向鍵移動・選取附近魚類，使用工具捕獲");
        Frame(R(24,100,304,56),navy,teal);
        Label(R(36,105,280,22),"氧氣   "+Mathf.CeilToInt(oxygen)+" / "+(int)maxOxygen,18);
        Box(R(38,135,275,10),dark);Box(R(38,135,275*oxygen/maxOxygen,10),oxygen<12?new Color32(232,98,90,255):teal);
        Frame(R(944,100,320,602),navy,gold);
        Label(R(962,113,280,42),"魚類圖鑑",28,gold,TextAnchor.MiddleLeft,true);
        for(int i=0;i<15;i++){
            float y=161+i*27;
            Atlas(fishAtlas,i,4,4,R(963,y,45,27));
            Label(R(1012,y,175,27),discovery[i]>0?names[i]:"？？？",16,discovery[i]>0?rankColors[rarity[i]]:new Color32(129,149,157,255));
            Label(R(1177,y,65,27),discovery[i]>0?"×"+discovery[i]:"—",16,ink,TextAnchor.MiddleRight);
        }
        Label(R(962,572,285,33),"捕獲進度    "+caught+" / 5",23,ink,TextAnchor.MiddleLeft,true);
        for(int i=0;i<5;i++)Box(R(962+i*57,611,49,10),i<caught?gold:new Color32(67,91,105,255));
        if(Button(R(962,644,285,44),"返回拉麵店",panel))Go(ScreenPage.Restaurant);
        Frame(R(24,649,222,48),navy,teal);Label(R(36,649,198,48),"工具："+equipName[tool],17);
        if(Button(R(254,649,145,48),"切換工具",panel)){for(int i=1;i<=8;i++){int t=(tool+i)%8;if(gear[t]&&t>=2&&t!=6){tool=t;SaveProgress();break;}}}
        GUI.enabled=prev;
        if(capture>=0)DrawCapture();
        else if(fightTarget!=null)DrawCatchChallenge();
    }
    void DrawCapture(){
        Box(R(0,0,W,H),new Color(0,0,0,.62f));Color rim=rankColors[rarity[capture]];
        Frame(R(389,105,502,510),navy,rim);
        Label(R(410,125,460,40),newCatch?"首次捕獲！":"成功捕獲！",30,gold,TextAnchor.MiddleCenter,true);
        Box(R(427,177,426,174),panel);Atlas(fishAtlas,capture,4,4,R(444,179,392,166));
        Label(R(410,360,460,48),names[capture],34,ink,TextAnchor.MiddleCenter,true);
        Frame(R(545,412,190,46),panel,rim);Label(R(545,412,190,46),ranks[rarity[capture]],23,rim,TextAnchor.MiddleCenter,true);
        Label(R(410,472,460,30),(Edible(capture)?"參考價值  ":"圖鑑獎勵  ")+prices[capture]+" 金幣   |   "+caught+"/5",20,ink,TextAnchor.MiddleCenter);
        if(Button(R(459,540,362,49),pendingReturn?"捕獲完成・返回拉麵店":"繼續探索",panel)){
            capture=-1;if(pendingReturn)Go(ScreenPage.Restaurant);
        }
    }
    // Original tiny pixel characters, rendered at runtime without extra art files.
    void Person(Rect r,int variant,bool chef=false){
        string[] pixels={
            "....hhhh....","...hhhhhh...","..hhhhhhhh..","..hssssssh..",
            "..sesesses..","..ssssssss..","...ssmsss...","...ssssss...",
            "..cccccccc..",".cccccccccc.",".ccwccwwccc.",".ccwccwwccc.",
            ".ssccccccss.",".ssccccccss.","...cccccc...","...pppppp...",
            "...pp..pp...","...pp..pp...","..ddd..ddd.."};
        Color[] clothes={new Color32(56,132,148,255),new Color32(158,88,64,255),new Color32(116,125,74,255),new Color32(107,91,152,255),new Color32(73,93,116,255),new Color32(166,116,60,255)};
        Color cloth=chef?new Color32(239,230,206,255):clothes[variant%clothes.Length];
        Color skin=variant%3==0?new Color32(199,145,105,255):new Color32(240,191,145,255);
        float u=Mathf.Min(r.width/12,r.height/19);
        for(int y=0;y<pixels.Length;y++)for(int x=0;x<pixels[y].Length;x++){
            char ch=pixels[y][x];if(ch=='.')continue;
            Color c=ch=='h'?(chef?Color.white:new Color32(65,48,41,255)):ch=='s'?skin:ch=='e'||ch=='m'?new Color32(71,43,40,255):ch=='c'?cloth:ch=='w'?new Color32(224,204,166,255):ch=='p'?new Color32(49,59,73,255):dark;
            Box(R(r.center.x-6*u+x*u,r.y+y*u,u+.15f,u+.15f),c);
        }
    }
    void TicketCard(Ticket t,int index){
        float x=24+index*414;bool sel=t==active;
        Frame(R(x,100,402,154),sel?new Color32(29,68,71,255):navy,sel?teal:gold);
        float offset=Mathf.Max(0,1-t.age/.65f)*54;
        Person(R(x+9+offset,106,60,92),t.guest);
        Label(R(x+80,106,238,24),guestNames[t.guest]+"  #"+t.number,17,gold,TextAnchor.MiddleLeft,true);
        Label(R(x+80,132,307,29),DishName(t.broth,t.fish),22,ink,TextAnchor.MiddleLeft,true);
        Label(R(x+80,163,307,25),MaskText(t.mask),16);
        Label(R(x+318,108,70,25),Mathf.CeilToInt(t.left)+" 秒",18,t.left<15?red:teal,TextAnchor.MiddleRight,true);
        Box(R(x+12,199,378,7),dark);Box(R(x+12,199,378*Mathf.Clamp01(t.left/t.duration),7),t.left<15?red:teal);
        string state=(t.noodles?"麵✓":t.boiling?"麵 "+t.noodleTime.ToString("0.0")+"秒":"未煮麵")+" / "+(t.fish<0?"無主料":t.fishReady?"主料✓":t.frying?(t.flipped?"反 ":"正 ")+t.fryTime.ToString("0.0")+"秒":"未煎主料");
        Label(R(x+13,214,244,30),state,15,ink);
        if(Button(R(x+265,211,124,35),sel?"處理中":"處理訂單",panel,!sel))SelectTicket(t);
    }
    void CookMeter(Rect r,float time,float min,float max){
        float scale=max+2;Box(r,dark);Box(R(r.x+r.width*min/scale,r.y,r.width*(max-min)/scale,r.height),new Color32(65,122,88,255));
        Box(R(r.x+Mathf.Min(r.width-3,r.width*time/scale),r.y,3,r.height),gold);
    }
    void DrawRestaurant(){
        Background(kitchen);
        bool prev=GUI.enabled;GUI.enabled=prev&&!upgradeOpen;
        string serviceState=accepting?"營業中":tickets.Count>0?"準備打烊":"休息中";
        Top("深海拉麵屋  /  "+serviceState,accepting?"讀取客人訂單 → 配料 → 煮麵／煎主料 → 準時出餐":
            tickets.Count>0?"已停止接新單，完成現有訂單即可離開":"自由探索海港、農場或裝備商店；準備好再開始營業");
        for(int i=0;i<3;i++){
            if(i<tickets.Count)TicketCard(tickets[i],i);
            else{
                float x=24+i*414;Frame(R(x,100,402,154),new Color32(16,35,52,222),new Color32(77,100,108,255));
                Label(R(x+10,135,382,44),!accepting?"尚未營業／不接新單":i<Capacity()?"等待下一位客人":"擴充廚房以解鎖席位",20,teal,TextAnchor.MiddleCenter);
            }
        }
        Frame(R(24,267,320,343),navy,gold);
        Person(R(37,276,51,78),0,true);
        Label(R(98,276,230,33),chefRanks[chefRank]+"廚師",24,gold,TextAnchor.MiddleLeft,true);
        Label(R(98,309,230,28),"出餐 "+sold+"  /  逾時 "+missed,16);
        Label(R(41,359,285,30),"煮麵鍋  "+NoodleBusy()+" / "+stoves,23,gold,TextAnchor.MiddleLeft,true);
        var t=active;
        float nt=t==null?0:t.noodleTime;
        CookMeter(R(42,400,284,15),nt,NoodleMin(),NoodleMax());
        Label(R(42,422,284,33),t==null?"先選擇訂單":t.noodles?"麵條完成":t.boiling?nt.ToString("0.0")+" 秒｜綠區取出":"等待煮麵",18);
        if(Button(R(42,462,284,48),t!=null&&t.boiling?"取出麵條":"開始煮麵",panel,t!=null&&!t.noodles&&(t.boiling||NoodleBusy()<stoves)))NoodleAction();
        Label(R(42,520,284,25),NoodleMin().ToString("0.0")+"～"+NoodleMax().ToString("0.0")+" 秒為最佳火候",16,teal);
        if(Button(R(42,553,284,43),"廚師培訓／廚房升級"))upgradeOpen=true;

        Frame(R(357,267,566,343),navy,gold);
        Label(R(375,273,530,30),t==null?"等待接單": "訂單 #"+t.number+" 料理預覽",23,gold,TextAnchor.MiddleCenter,true);
        DrawBowl(R(499,311,282,214),t!=null&&menuPrepared);
        Label(R(373,526,534,30),t!=null&&menuPrepared?DishName(soup,selectedFish):"請依照訂單選擇食材",20,ink,TextAnchor.MiddleCenter);
        if(Button(R(375,561,247,40),"拉麵選單",panel,t!=null&&!t.frying))Go(ScreenPage.Menu);
        if(Button(R(635,561,270,40),"完成出餐",new Color32(42,107,91,255),t!=null))Serve();

        Frame(R(936,267,320,343),navy,gold);
        Label(R(951,278,290,34),"主料煎台  "+FryBusy()+" / "+pans,23,gold,TextAnchor.MiddleLeft,true);
        if(t!=null&&IsProtein(t.fish))DrawProtein(t.fish,R(1040,320,110,57));
        bool needsFish=t!=null&&IsProtein(t.fish);
        bool inWindow=needsFish&&t.frying&&t.fryTime>=FryMin()&&t.fryTime<=FryMax();
        string fryTitle=!needsFish?"此訂單不需煎主料":ProteinName(t.fish)+" ・ "+(t.fishReady?"兩面完成":t.frying?(t.flipped?"第二面":"第一面"):t.fryFailed?"過熟，請重煎":"等待下鍋");
        Label(R(951,379,290,24),fryTitle,17,t!=null&&t.fryFailed?red:ink);
        CookMeter(R(953,412,285,15),!needsFish||!t.frying?0:t.fryTime,FryMin(),FryMax());
        if(needsFish&&t.fishReady)Box(R(953,412,285,15),teal);
        string fryHint=!needsFish?"經典拉麵不需煎主料":t.fishReady?"主料完成，可準備出餐":
            t.frying?(inWindow?"現在可以"+(t.flipped?"起鍋":"翻面")+"！ 剩 "+Mathf.Max(0,FryMax()-t.fryTime).ToString("0.0")+" 秒":"加熱中 "+t.fryTime.ToString("0.0")+" 秒｜等待綠區"):
            !ExactRecipe(t)?"先確認訂單的完整食材":ProteinStock(t.fish)<=0?"指定主料不足，請加購":FryBusy()>=pans?"煎台已滿，請切換訂單":"兩面都要煎至綠色區";
        Label(R(953,433,285,26),fryHint,16,inWindow||needsFish&&t.fishReady?teal:ink);
        string fryButton=!needsFish?"不需煎主料":t.fishReady?"已完成煎製":t.frying?(t.flipped?"起鍋":"翻面"):
            !ExactRecipe(t)?"確認料理配方":ProteinStock(t.fish)<=0?"加購指定主料":FryBusy()>=pans?"等待空煎台":t.fryFailed?"重新煎製":t.fish==ChickenId?"開始煎雞肉":"開始煎魚";
        bool canFry=needsFish&&!t.fishReady&&t.fryRetryDelay<=0;
        if(Button(R(953,468,285,47),fryButton,inWindow?new Color32(43,111,99,255):panel,canFry))FryAction();
        int count=0;foreach(int n in inventory)count+=n;
        Label(R(953,528,285,28),needsFish?ProteinName(t.fish)+" 庫存 "+ProteinStock(t.fish)+" 份":"海鮮庫存  "+count+" 份",18,teal);
        Label(R(953,556,285,27),FryMin().ToString("0.0")+"～"+FryMax().ToString("0.0")+" 秒｜過熟自動清鍋",16,ink);

        if(Button(R(24,649,228,47),accepting?"停止接新訂單":"開始營業",accepting?panel:new Color32(43,111,99,255)))ToggleService();
        bool idle=tickets.Count==0;
        if(Button(R(264,649,210,47),"再次潛水",panel,idle))Go(ScreenPage.Diving);
        if(Button(R(486,649,210,47),"裝備商店",panel,idle))Go(ScreenPage.Equipment);
        if(Button(R(708,649,290,47),idle?"前往海港農場":"完成訂單後前往農場",panel,idle))Go(ScreenPage.Farm);
        if(Button(R(1010,649,246,47),"存檔返回主選單",panel,idle)){ClearTickets();ResetMeal();Go(ScreenPage.Title);}
        GUI.enabled=prev;
        if(upgradeOpen)DrawKitchenUpgrade();
    }
    void DrawKitchenUpgrade(){
        Box(R(0,0,W,H),new Color(0,0,0,.72f));Frame(R(240,116,800,488),navy,gold);
        Label(R(266,131,748,45),"廚師培訓與廚房升級",32,gold,TextAnchor.MiddleCenter,true);
        Person(R(279,192,68,105),0,true);
        Label(R(365,188,650,35),"目前： "+chefRanks[chefRank]+"廚師",24,ink,TextAnchor.MiddleLeft,true);
        Label(R(365,225,650,29),chefRank<4?"下一級："+chefRanks[chefRank+1]+"｜出餐 "+sold+" / "+rankMeals[chefRank]:"已達最高段位",19,teal);
        Label(R(365,258,630,24),"升級增加小費與烹調容錯時間",16);
        if(Button(R(365,290,525,45),chefRank<4?"送去培訓  "+rankCosts[chefRank]+" 金幣":"最高段位",panel,chefRank<4&&coins>=rankCosts[chefRank]&&sold>=rankMeals[chefRank]))TrainChef();
        Label(R(278,353,370,34),"煮麵鍋  "+stoves+" / 3",23,gold);
        Label(R(664,353,350,34),"海鮮煎台  "+pans+" / 3",23,gold);
        Label(R(278,393,370,30),"可同時煮 "+stoves+" 份訂單",18);
        Label(R(664,393,350,30),"可同時煎 "+pans+" 份海鮮",18);
        if(Button(R(278,433,340,50),stoves<3?"新增爐具  "+250*stoves+" 金幣":"已擴充至上限",panel,stoves<3&&coins>=250*stoves))BuyStation(true);
        if(Button(R(664,433,340,50),pans<3?"新增煎台  "+300*pans+" 金幣":"已擴充至上限",panel,pans<3&&coins>=300*pans))BuyStation(false);
        Label(R(278,500,726,27),"目前最多可同時接 "+Capacity()+" 張訂單",19,teal,TextAnchor.MiddleCenter);
        if(Button(R(469,542,342,45),"返回營業"))upgradeOpen=false;
    }
    // This artwork is not an evenly spaced 4x4 grid. Use exact source rectangles
    // in the original 1536 x 1024 atlas (top-left pixel coordinates).
    static readonly Rect[] ramenSprites = {
        new Rect(31,12,336,279), new Rect(423,60,313,199),
        new Rect(798,60,317,199), new Rect(1175,61,318,198),
        new Rect(44,312,302,235), new Rect(417,317,323,228),
        new Rect(816,330,288,212), new Rect(1198,290,288,262),
        new Rect(58,576,281,188), new Rect(416,585,320,162),
        new Rect(813,575,297,183), new Rect(1176,573,314,191),
        new Rect(43,793,301,204), new Rect(418,798,323,196),
        new Rect(796,805,314,182), new Rect(1178,795,324,204)
    };
    void DrawRamenSprite(int id,Rect target){
        if(!foodAtlas || id<0 || id>=ramenSprites.Length)return;
        Rect s=ramenSprites[id];
        Rect uv=new Rect(s.x/1536f,1f-s.yMax/1024f,s.width/1536f,s.height/1024f);
        GUI.DrawTextureWithTexCoords(target,foodAtlas,uv,true);
    }
    Rect FoodAt(Rect bowl,float x,float y,float w,float h){
        return R(bowl.x+bowl.width*x,bowl.y+bowl.height*y,bowl.width*w,bowl.height*h);
    }
    void DrawBowl(Rect area,bool filled){
        // Preserve the bowl's original aspect ratio rather than cropping its foot.
        float aspect=ramenSprites[0].width/ramenSprites[0].height;
        float w=Mathf.Min(area.width,area.height*aspect), h=w/aspect;
        Rect bowl=R(area.center.x-w*.5f,area.center.y-h*.5f,w,h);
        DrawRamenSprite(0,bowl);
        if(!filled)return;
        // Layer the soup and toppings inside the opening, with the rim kept clear.
        DrawRamenSprite(soup==3?1:soup+1,FoodAt(bowl,.08f,.18f,.84f,.54f));
        if(topping[2])DrawRamenSprite(7,FoodAt(bowl,.12f,.10f,.24f,.34f));
        DrawRamenSprite(4,FoodAt(bowl,.19f,.23f,.60f,.36f));
        if(topping[0])DrawRamenSprite(5,FoodAt(bowl,.12f,.40f,.41f,.25f));
        if(topping[1])DrawRamenSprite(6,FoodAt(bowl,.64f,.29f,.26f,.24f));
        if(IsProtein(selectedFish))DrawProtein(selectedFish,FoodAt(bowl,.48f,.47f,.39f,.20f));
        if(topping[3])DrawRamenSprite(8,FoodAt(bowl,.41f,.31f,.20f,.17f));
    }
    void DrawMenu(){
        Background(kitchen);
        Box(R(0,90,W,630),new Color(.03f,.05f,.07f,.75f));
        Top("拉麵選單",active==null?"訂單已結束": "客人要："+DishName(active.broth,active.fish)+"｜"+MaskText(active.mask)+"｜剩 "+Mathf.CeilToInt(active.left)+" 秒");
        Frame(R(24,104,465,520),navy,gold);
        Label(R(42,118,428,35),"料理預覽",26,gold,TextAnchor.MiddleCenter,true);
        DrawBowl(R(48,166,417,334),true);
        Label(R(42,514,428,38),DishName(soup,selectedFish),24,ink,TextAnchor.MiddleCenter,true);
        Label(R(42,562,428,35),"預計售價  "+Value()+" 金幣",21,gold,TextAnchor.MiddleCenter);
        Frame(R(508,104,748,520),navy,gold);
        Label(R(528,118,700,34),"湯底",23,gold,TextAnchor.MiddleLeft,true);
        for(int i=0;i<4;i++){if(Button(R(528+i*176,157,165,46),brothNames[i],soup==i?new Color32(43,111,99,255):panel)){soup=i;menuPrepared=false;}}
        Label(R(528,218,700,34),"基本配料",22,gold,TextAnchor.MiddleLeft,true);
        for(int i=0;i<4;i++){
            int f=ToppingFarm(i);Rect r=R(528+i*176,248,165,44);
            if(Button(r,(topping[i]?"✓ ":"＋ ")+toppings[i]+(f<0?"":" ×"+farmStock[f]),topping[i]?new Color32(43,111,99,255):panel)){topping[i]=!topping[i];menuPrepared=false;}
            if(f>=0&&Button(R(528+i*176,296,165,30),"加購 "+farmBuy[f],panel,coins>=farmBuy[f]))BuyFarm(f);
            if(f<0)Label(R(528+i*176,296,165,30),"基本供應",15,teal,TextAnchor.MiddleCenter);
        }
        Label(R(528,328,460,34),"主料（魚類／雞肉，訂單優先）",23,gold,TextAnchor.MiddleLeft,true);
        int pages=Mathf.Max(1,(seafoodOrder.Count+5)/6);
        seafoodPage=Mathf.Clamp(seafoodPage,0,pages-1);
        if(Event.current.type==EventType.ScrollWheel && R(508,350,748,188).Contains(Event.current.mousePosition) && phase==0){
            seafoodPage=Mathf.Clamp(seafoodPage+(Event.current.delta.y>0?1:-1),0,pages-1);Event.current.Use();
        }
        Label(R(1000,328,225,34),"第 "+(seafoodPage+1)+" / "+pages+" 頁",17,teal,TextAnchor.MiddleRight);
        for(int i=0;i<6;i++){
            int index=seafoodPage*6+i;if(index>=seafoodOrder.Count)break;
            int id=seafoodOrder[index];float x=528+(i%3)*232,y=368+(i/3)*87;
            Frame(R(x,y,218,79),selectedFish==id?new Color32(29,84,77,255):panel,selectedFish==id?teal:new Color32(91,120,129,255));
            if(id==ChickenId)DrawProtein(id,R(x+5,y+5,64,46));else Atlas(fishAtlas,id,4,4,R(x+5,y+5,64,46));
            int stock=ProteinStock(id),cost=ProteinPrice(id);
            bool locked=active!=null&&active.fishReady;
            Label(R(x+73,y+3,137,22),ProteinName(id)+" ×"+stock,16);
            Label(R(x+6,y+50,64,22),id==ChickenId?"農場":ranks[rarity[id]],13,id==ChickenId?teal:rankColors[rarity[id]],TextAnchor.MiddleCenter);
            if(Button(R(x+72,y+34,138,35),locked&&selectedFish==id?"已煎好":selectedFish==id&&stock>0?"已選擇":stock>0?"使用":"加購 "+cost,panel,!locked&&(selectedFish!=id||stock==0)&&(stock>0||coins>=cost))){
                if(stock==0){coins-=cost;BuyProtein(id);Toast("已購買 "+ProteinName(id));SaveProgress();}
                selectedFish=id;menuPrepared=false;
            }
        }
        if(Button(R(528,548,218,42),"一般拉麵",selectedFish<0?new Color32(43,111,99,255):panel,active==null||!active.fishReady)){selectedFish=-1;menuPrepared=false;}
        if(Button(R(760,548,102,42),"上一頁",panel,seafoodPage>0))seafoodPage--;
        if(Button(R(873,548,105,42),"下一頁",panel,seafoodPage+1<pages))seafoodPage++;
        if(Button(R(991,548,235,42),"確認並返回",new Color32(42,107,91,255))){menuPrepared=true;StoreTicket();Go(ScreenPage.Restaurant);}
        if(Button(R(24,650,222,47),"返回拉麵店")){StoreTicket();Go(ScreenPage.Restaurant);}
        int recipes=0;foreach(bool opened in recipeUnlocked)if(opened)recipes++;
        Label(R(880,650,368,47),"食譜紀錄 "+recipes+" / 15",17,ink,TextAnchor.MiddleRight);
    }
    // Compact original pixel art, constructed from rectangles so the update
    // works with the existing four artwork files and needs no new texture imports.
    void PixelPattern(Rect r,string[] rows,Color[] colors){
        int cols=rows[0].Length;float px=Mathf.Min(r.width/cols,r.height/rows.Length);
        float ox=r.center.x-cols*px/2,oy=r.center.y-rows.Length*px/2;
        for(int y=0;y<rows.Length;y++)for(int x=0;x<rows[y].Length;x++){
            int c=rows[y][x]-'1';if(c>=0&&c<colors.Length)Box(R(ox+x*px,oy+y*px,px+.05f,px+.05f),colors[c]);
        }
    }
    static readonly string[] chickenMeatPixels={
        "....111111....","..112222221...","..1233333321..",".123333333321.",
        "12333333333321","12222222222221",".111111111111.","...44444444..."};
    static readonly Color[] chickenMeatColors={new Color32(140,78,45,255),new Color32(226,157,89,255),new Color32(255,218,160,255),new Color32(184,117,67,255)};
    void DrawProtein(int id,Rect r){
        if(id==ChickenId)PixelPattern(r,chickenMeatPixels,chickenMeatColors);
        else if(Edible(id))DrawRamenSprite(FoodFor(id),r);
    }
    static readonly string[] pigPixels={
        "....11...11.....","...1221.1221....","..12222222221...","..122222222221..",
        ".1222322232221..",".1222222224421..",".1222222224421..","..12222222221.11",
        "...111111111111.","...11....11.....","...11....11....."};
    static readonly string[] chickenPixels={
        ".......444......","......44114.....","......122211....","......1232215...",
        ".....1222221....","..11122222221...","..122222222221..","...12222222221..",
        "....111111111...","......55.55.....",".....555.555...."};
    static readonly string[] onionPixels={
        ".....2..........",".....22...2.....","..2..22..22..2..","..22.22..22.22..",
        "...2222.22222...","....22222222....",".....333333.....",".....333333.....",
        ".....333333.....","......3333......","......1111......"};
    static readonly Color[] pigColors={new Color32(116,60,63,255),new Color32(234,139,150,255),new Color32(75,40,47,255),new Color32(248,175,177,255)};
    static readonly Color[] henColors={new Color32(117,80,62,255),new Color32(255,241,205,255),new Color32(33,45,49,255),new Color32(206,74,66,255),new Color32(229,165,67,255)};
    static readonly Color[] onionColors={new Color32(153,100,65,255),new Color32(60,129,74,255),new Color32(223,238,177,255)};
    void FarmLandscape(Rect r,int i){
        Box(r,new Color32(158,201,192,255));
        Box(R(r.x,r.y+r.height*.59f,r.width,r.height*.41f),new Color32(100,143,87,255));
        for(int k=0;k<5;k++)Box(R(r.x+12+k*50,r.y+r.height*.3f-(k%2)*9,28,7),new Color32(216,231,202,255));
        if(i==2){
            for(int k=0;k<3;k++){
                Box(R(r.x+13,r.y+95+k*19,r.width-26,11),new Color32(145,90,56,255));
                for(int j=0;j<3;j++)PixelPattern(R(r.x+15+j*78,r.y+55+k*14,62,61),onionPixels,onionColors);
            }
        }else{
            Color wood=new Color32(153,106,72,255);
            Box(R(r.x+13,r.y+28,88,80),wood);Box(R(r.x+9,r.y+22,96,12),new Color32(126,70,53,255));
            Box(R(r.x+39,r.y+63,35,45),new Color32(70,54,48,255));
            for(int k=0;k<6;k++)Box(R(r.x+6+k*46,r.y+130,7,41),wood);
            Box(R(r.x+6,r.y+140,r.width-12,7),wood);
            float shift=farmTimer[i]>0?Mathf.Sin(Time.unscaledTime*2+i)*5:0;
            if(i==0){PixelPattern(R(r.x+88+shift,r.y+75,104,70),pigPixels,pigColors);PixelPattern(R(r.x+168-shift,r.y+101,64,43),pigPixels,pigColors);}
            else{PixelPattern(R(r.x+101+shift,r.y+76,90,80),chickenPixels,henColors);PixelPattern(R(r.x+183-shift,r.y+102,62,55),chickenPixels,henColors);}
        }
    }
    void DrawFarm(){
        Box(R(0,0,W,H),new Color32(30,66,65,255));
        Top("海港農場","生產食材 → 收穫送往廚房；捕魚和營業時也會繼續生長");
        int[] display={0,2,1,3};
        for(int n=0;n<4;n++){
            int i=display[n];float x=24+n*311;
            Frame(R(x,106,295,501),navy,farmTimer[i]==0?teal:gold);
            Label(R(x+12,115,271,40),farmSites[i],24,gold,TextAnchor.MiddleCenter,true);
            FarmLandscape(R(x+12,159,271,176),i);
            Label(R(x+14,348,267,33),farmNames[i]+"庫存："+farmStock[i]+" 份",23,ink,TextAnchor.MiddleCenter,true);
            Label(R(x+14,386,267,28),"每次收成 "+farmYield[i]+" 份｜"+farmDuration[i]+" 秒",17,teal,TextAnchor.MiddleCenter);
            float progress=farmTimer[i]<0?0:1-Mathf.Clamp01(farmTimer[i]/farmDuration[i]);
            Box(R(x+19,426,257,12),dark);Box(R(x+19,426,257*progress,12),teal);
            Label(R(x+14,443,267,27),farmTimer[i]<0?farmWaiting[i]:farmTimer[i]==0?"可以採收！":farmGrowing[i]+"・"+Mathf.CeilToInt(farmTimer[i])+" 秒",18,farmTimer[i]==0?gold:ink,TextAnchor.MiddleCenter);
            string action=farmTimer[i]==0?"收成 "+farmYield[i]+" 份":farmTimer[i]<0?farmActions[i]+"（"+farmCost[i]+" 金幣）":farmGrowing[i];
            if(Button(R(x+18,479,259,47),action,farmTimer[i]==0?new Color32(43,111,99,255):panel,farmTimer[i]==0||farmTimer[i]<0&&coins>=farmCost[i]))FarmAction(i);
            if(Button(R(x+18,539,259,40),"購買"+farmNames[i]+"（"+farmBuy[i]+" 金幣）",panel,coins>=farmBuy[i]))BuyFarm(i);
        }
        if(Button(R(24,649,280,47),"返回拉麵店"))Go(ScreenPage.Restaurant);
        if(Button(R(320,649,280,47),"直接出海捕魚"))Go(ScreenPage.Diving);
        Label(R(640,649,616,47),"雞肉入庫後，客人有機會點雞白湯雞肉拉麵",18,ink,TextAnchor.MiddleRight);
    }
    void DrawEquipment(){
        Background(shop);Box(R(0,88,W,632),new Color(.025f,.065f,.08f,.66f));
        Top("港邊裝備商店","購買裝備，下一次潛水即可使用");
        for(int i=0;i<8;i++){
            int col=i%4,row=i/4;float x=24+col*311,y=107+row*254;
            Frame(R(x,y,295,241),navy,gear[i]?teal:gold);
            Atlas(gearAtlas,i,4,3,R(x+67,y+8,161,113));
            Label(R(x+12,y+122,271,30),equipName[i],23,ink,TextAnchor.MiddleCenter,true);
            Label(R(x+12,y+157,271,26),equipInfo[i],16,teal,TextAnchor.MiddleCenter);
            if(Button(R(x+20,y+190,255,39),gear[i]?"已擁有":"購買  "+equipPrice[i],panel,!gear[i]&&coins>=equipPrice[i])){
                coins-=equipPrice[i];gear[i]=true;if(i>=2&&i!=6)tool=i;Toast("裝備購買成功："+equipName[i]);SaveProgress();
            }
        }
        if(Button(R(24,650,242,47),"返回拉麵店"))Go(ScreenPage.Restaurant);
        if(Button(R(518,650,244,47),"前往海港農場"))Go(ScreenPage.Farm);
        if(Button(R(1014,650,242,47),"開始下一次潛水",new Color32(42,107,91,255))){Go(ScreenPage.Diving);}
    }
}
