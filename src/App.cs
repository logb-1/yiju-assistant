using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

class Assistant : Form {
    static Color navy=Color.FromArgb(17,27,42), panel=Color.FromArgb(33,48,68);
    static Color paper=Color.FromArgb(237,244,252), gray=Color.FromArgb(170,192,211);
    static Color mint=Color.FromArgb(116,232,201), goldColor=Color.FromArgb(255,210,133);
    readonly Font normal=new Font("Microsoft YaHei UI",10);
    readonly Font strong=new Font("Microsoft YaHei UI",11,FontStyle.Bold);
    readonly Font small=new Font("Microsoft YaHei UI",9);
    readonly Scanner scanner=new Scanner();
    readonly Timer timer=new Timer{Interval=390};
    readonly Timer delay=new Timer{Interval=180};
    readonly Stack<string> history=new Stack<string>();
    readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JccDesk","areas.txt");
    TextBox owned,shop,gold,cap;
    Label state,action,lineup,traits,details,log;
    Button watch,calibrate,compact;
    Button[] cells=new Button[5];
    CheckBox automatic,manualGold;
    Rectangle[] boxes;
    bool live,busy,writing,mini;
    Reading previous;
    string pending="",displayKey="";
    int epoch,revision;
    double scale;

    T Place<T>(T control,int x,int y,int w,int h) where T:Control{
        control.SetBounds(x,y,w,h);
        control.Font=normal;
        control.ForeColor=paper;
        control.BackColor=navy;
        Controls.Add(control);
        return control;
    }
    Label TextAt(string value,int x,int y,int w,int h,Color color,Font font){
        var c=Place(new Label{Text=value,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
        c.ForeColor=color;c.Font=font;
        return c;
    }
    Button Btn(string text,int x,int y,int w,Action click,bool accent=false){
        var b=Place(new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},x,y,w,32);
        b.FlatAppearance.BorderSize=0;
        b.BackColor=accent?mint:panel;
        if(accent)b.ForeColor=navy;
        b.Click+=(s,e)=>click();
        return b;
    }
    TextBox Edit(string text,int x,int y,int w,int h=29){
        var c=Place(new TextBox{Text=text,Multiline=h>32,BorderStyle=BorderStyle.FixedSingle,
            ScrollBars=h>32?ScrollBars.Vertical:ScrollBars.None},x,y,w,h);
        c.BackColor=panel;
        c.TextChanged+=(s,e)=>{if(!writing)Schedule();};
        return c;
    }
    public Assistant(){
        Text="弈局助手  ·  本地计算";
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        ClientSize=new Size(454,628);
        BackColor=navy;TopMost=true;
        calibrate=Btn("框选区域",14,12,98,Calibrate);
        watch=Btn("开始监测",120,12,112,Toggle,true);
        compact=Btn("精简",240,12,72,ResizePanel);
        Btn("说明",320,12,60,Help);
        var pin=Place(new CheckBox{Text="置顶",Checked=true},386,12,65,32);
        pin.CheckedChanged+=(s,e)=>TopMost=pin.Checked;
        state=TextAt("暂停中  ·  可手动输入或框选区域",14,49,430,25,gray,small);
        action=TextAt("输入局面后查看购牌建议",14,77,428,54,goldColor,strong);
        lineup=TextAt("",14,132,428,65,paper,normal);
        traits=TextAt("",14,199,428,46,mint,small);
        details=TextAt("",14,245,428,26,gray,small);
        log=TextAt("持有棋子包括场上和备战席，按实际情况增删。",14,271,430,26,goldColor,small);
        TextAt("当前商店   ·   点击下方棋子记入持有",14,303,430,24,gray,small);
        shop=Edit("- - - - -",14,332,426);
        for(int i=0;i<5;i++){
            int k=i; cells[i]=Btn((i+1)+"  —",14+86*i,367,82,()=>AddSlot(k));
            cells[i].Font=small;
        }
        TextAt("金币",14,410,44,30,gray,normal);
        gold=Edit("32",60,412,56);
        TextAt("人口上限",132,410,78,30,gray,normal);
        cap=Edit("4",210,412,44);
        automatic=Place(new CheckBox{Text="自动记牌"},265,410,94,30);
        manualGold=Place(new CheckBox{Text="手填金"},363,410,87,30);
        manualGold.CheckedChanged+=(s,e)=>{
            automatic.Checked=false;
            automatic.Enabled=!manualGold.Checked;
            gold.ReadOnly=live&&!manualGold.Checked;
            previous=null;pending=displayKey="";
            epoch++;
            log.Text=manualGold.Checked?"请手动更新金币，自动记牌已关闭":"金币将随监测更新";
            Schedule();
        };
        automatic.CheckedChanged+=(s,e)=>{previous=null; log.Text=automatic.Checked?"自动记牌已开，漏记或误记请及时修正":"点击商店棋子可手动记牌";};
        TextAt("持有棋子  ·  空格分隔，例如 伊莉丝2 纳尔 凯南",14,450,428,24,gray,small);
        owned=Edit("",14,478,426,65);
        owned.TextChanged+=(s,e)=>{if(!writing){history.Clear();previous=null;}};
        Btn("撤销记牌",14,554,100,Undo);
        Btn("新对局",123,554,86,Reset);
        Btn("示例",218,554,78,Example);
        Btn("英雄列表",305,554,135,Library);
        TextAt("规则估分  ·  未计技能、装备和对手  ·  监测时请勿遮挡商店",14,593,434,26,gray,small);
        timer.Tick+=Scan;
        delay.Tick+=(s,e)=>{delay.Stop();Compute();};
        using(var g=CreateGraphics())scale=g.DpiX/96.0;
        // Keep the panel usable on laptop displays with high Windows scaling.
        double ui=Math.Min(scale,(Screen.PrimaryScreen.WorkingArea.Height-68)/628.0);
        if(ui<scale)foreach(Control c in Controls)c.Font=new Font(c.Font.FontFamily,(float)(c.Font.Size*ui/scale),c.Font.Style);
        Scale(new SizeF((float)ui,(float)ui));scale=ui;
        Location=new Point(20,20);
        LoadAreas();
        FormClosing+=(s,e)=>{live=false;epoch++;revision++;timer.Stop();delay.Stop();};
    }
    void ResizePanel(){
        mini=!mini;
        compact.Text=mini?"展开":"精简";
        ClientSize=new Size(ClientSize.Width,(int)Math.Round((mini?300:628)*scale));
        var area=Screen.FromControl(this).WorkingArea;
        if(Bottom>area.Bottom)Top=Math.Max(area.Top,area.Bottom-Height);
    }
    void LoadAreas(){
        try{
            var rows=File.ReadAllLines(config);
            if(rows.Length!=6)return;
            var saved=rows.Select(row=>row.Split(',').Select(int.Parse).ToArray())
                .Select(n=>new Rectangle(n[0],n[1],n[2],n[3])).ToArray();
            if(saved.All(r=>r.Width>=7 && r.Height>=7 && r.Width<=800 && r.Height<=220 &&
                Screen.AllScreens.Any(m=>m.Bounds.Contains(r)))){
                boxes=saved;state.Text="已恢复框选位置  ·  游戏就位后开始监测";
            }
        }catch(IOException){}catch(FormatException){}catch(IndexOutOfRangeException){}catch(UnauthorizedAccessException){}catch(OverflowException){}
    }
    async void Calibrate(){
        SetLive(false);
        var area=Screen.FromControl(this).Bounds;
        calibrate.Enabled=false;
        try{
            Hide();
            await Task.Delay(1400);
            using(var picker=new Picker(area)){
                if(picker.ShowDialog()!=DialogResult.OK)return;
                boxes=picker.Boxes;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllLines(config,boxes.Select(r=>string.Join(",",r.X,r.Y,r.Width,r.Height)));
            state.Text="框选完成  ·  点击开始监测";
        }catch(Exception ex){MessageBox.Show("框选或保存失败："+ex.Message);}
        finally{Show();calibrate.Enabled=true;}
    }
    void Toggle(){
        if(boxes==null){Calibrate();return;}
        SetLive(!live);
    }
    void SetLive(bool on){
        epoch++;live=on;pending=displayKey="";previous=null;
        watch.Text=live?"暂停监测":"开始监测";
        shop.ReadOnly=live;
        gold.ReadOnly=live&&!manualGold.Checked;
        timer.Enabled=live;
        state.Text=live?"读取中  ·  请保持商店和金币可见":"已暂停  ·  可修改金币和商店";
        if(live){ClearRecommendation("等待稳定画面");UpdateCells(new string[0]);}
        else Schedule();
    }
    void ClearRecommendation(string message){
        revision++;delay.Stop();
        action.Text=message;
        lineup.Text=traits.Text=details.Text="";
    }
    void Schedule(){
        ClearRecommendation("正在计算…");
        delay.Start();
    }
    async void Scan(object sender,EventArgs e){
        if(busy || !live)return;
        if(boxes.Any(r=>Bounds.IntersectsWith(r)) && WindowState!=FormWindowState.Minimized){
            state.Text="请移开助手窗口，露出框选区域";
            previous=null;pending=displayKey="";
            ClearRecommendation("框选区域被遮挡");return;
        }
        busy=true;
        int run=epoch;
        try{
            var areas=boxes;
            var read=await Task.Run(()=>scanner.Read(areas));
            if(IsDisposed || run!=epoch)return;
            if(manualGold.Checked)read.Gold=null;
            if(read.Key!=pending){
                pending=read.Key;
                displayKey="";
                state.Text="画面变化  ·  正在复核";
                ClearRecommendation("等待稳定画面");
                UpdateCells(new string[0]);
                return;
            }
            string balance=manualGold.Checked?gold.Text+" 金(手填)":read.Gold.HasValue?read.Gold+" 金":"金币未读出";
            state.Text=DateTime.Now.ToString("HH:mm:ss")+"   监测中   ·   "+balance+"   ·   "+string.Join(" ",read.Cells);
            if(read.Key==displayKey)return;
            displayKey=read.Key;
            int bought=Reading.Bought(previous,read);
            if(automatic.Checked && bought>=0 && !owned.Focused){
                var name=previous.Cells[bought];
                try{Record(name);log.Text="已记入 "+name+"  ·  如有误请撤销";}
                catch(Exception ex){log.Text=ex.Message;}
            }else if(bought>=0)log.Text="可能买入 "+previous.Cells[bought]+"，请核对持有列表";
            previous=read;
            writing=true;
            shop.Text=string.Join(" ",read.Cells);
            if(!manualGold.Checked)gold.Text=read.Gold.HasValue?read.Gold.Value.ToString():"";
            writing=false;
            Schedule();
        }catch(Exception ex){
            if(run==epoch && !IsDisposed){SetLive(false);ClearRecommendation("读取失败，请重新框选或手填");state.Text=ex.Message;}
        }finally{busy=false;}
    }
    void UpdateCells(string[] names){
        for(int i=0;i<5;i++){
            string name=i<names.Length?names[i]:"-";
            cells[i].Enabled=Season.All.ContainsKey(name);
            cells[i].Text=(i+1)+" "+(name.Length>3?name.Substring(0,3)+"…":name);
            cells[i].ForeColor=cells[i].Enabled?mint:gray;
        }
    }
    string[] Slots(){return Regex.Split(shop.Text.Trim(),@"[\s,，、]+").Where(x=>x!="").ToArray();}
    void AddSlot(int index){
        try{
            var slots=Slots();
            if(index>=slots.Length)return;
            int coins=0;
            bool deduct=!live||manualGold.Checked;
            if(deduct && (!int.TryParse(gold.Text,out coins)||coins<Season.All[slots[index]].Cost))
                throw new Exception("金币不足，请核对余额");
            Record(slots[index]);
            previous=null;
            if(deduct)gold.Text=(coins-Season.All[slots[index]].Cost).ToString();
            if(!live){
                slots[index]="-";shop.Text=string.Join(" ",slots);
            }
            Schedule();
        }catch(Exception ex){log.Text=ex.Message;}
    }
    void Record(string name){
        var list=Season.Add(Season.Parse(owned.Text),Season.All[name]);
        int n;
        if(!int.TryParse(cap.Text,out n)||list.Count>n+9)throw new Exception("无法记牌，请检查人口与备战席");
        history.Push(owned.Text+"\n"+gold.Text+"\n"+shop.Text);
        writing=true;
        owned.Text=string.Join(" ",list);
        writing=false;
        log.Text="已记入 "+name+"，实际售出后请手动删除";
    }
    void Undo(){
        if(history.Count==0){log.Text="没有可撤销的记牌";return;}
        var snapshot=history.Pop().Split('\n');
        writing=true;
        owned.Text=string.Join("\n",snapshot.Take(snapshot.Length-2));
        if(!live||manualGold.Checked)gold.Text=snapshot[snapshot.Length-2];
        if(!live)shop.Text=snapshot.Last();
        writing=false;previous=null;
        log.Text="已撤销上一笔记牌";Schedule();
    }
    async void Compute(){
        int run=revision;
        try{
            if(live && displayKey==""){ClearRecommendation("等待稳定画面");return;}
            var slots=Slots();
            UpdateCells(slots);
            if(slots.Length>5)throw new Exception("商店最多 5 张，空位用 - 表示");
            int n,money;
            if(!int.TryParse(cap.Text,out n)||n<1||n>12)throw new Exception("请填写 1 至 12 的人口上限");
            if(!int.TryParse(gold.Text,out money)||money<0||money>999)throw new Exception("请核对金币框，或暂停后手填金币");
            var list=Season.Parse(owned.Text);
            var candidates=slots.Select(s=>Season.All.ContainsKey(s)?Season.All[s]:null).ToArray();
            bool unknown=slots.Any(s=>s!="-"&&!Season.All.ContainsKey(s));
            if(live && candidates.All(h=>h==null))throw new Exception("未读出商店，请确认游戏画面或重新框选");
            if(!live && unknown)throw new Exception("请核对商店名称，空位填 -");
            var planner=new Planner(n,money,candidates);
            var best=await Task.Run(()=>planner.Solve(list));
            if(IsDisposed || revision!=run)return;
            string buys=string.Join(" → ",best.Slots.Select(i=>(i+1)+"."+slots[i]));
            action.Text=(unknown || live&&slots.Contains("-")?"仅已识别格 · ":"")+(buys.Length==0?"本轮存钱":"买 "+buys);
            lineup.Text="建议上场   "+string.Join("  ",best.Board.Select(p=>p.Label));
            traits.Text="羁绊   "+(best.Traits.Length==0?"暂无":string.Join("  ",best.Traits));
            details.Text="花 "+best.Cost+" 金  ·  剩 "+(money-best.Cost)+" 金  ·  对比存钱 +"+(best.Score-planner.Save.Score).ToString("0.00")+" 分";
        }catch(Exception ex){if(revision==run)ClearRecommendation(ex.Message);}
    }
    void Example(){
        SetLive(false);history.Clear();automatic.Checked=false;
        owned.Text="伊莉丝 伊莉丝 纳尔 凯南 妮蔻";
        gold.Text="32";cap.Text="4";shop.Text="伊莉丝 - - - -";
        log.Text="示例  ·  第 1 格可合成二星，点击棋子试记";
        Schedule();
    }
    void Reset(){
        if(owned.Text!="" && MessageBox.Show(this,"清空本局持有棋子和商店？","新对局",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        SetLive(false);history.Clear();owned.Clear();gold.Text="0";cap.Text="1";shop.Text="- - - - -";
        log.Text="请填写实际人口和持有棋子";
        Schedule();
    }
    void Library(){
        SetLive(false);
        using(var dialog=new Form{Text="点击添加持有棋子 · 监测已暂停",Width=560,Height=510,StartPosition=FormStartPosition.CenterParent})
        using(var grid=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true}){
            dialog.Controls.Add(grid);
            foreach(var hero in Season.All.Values.OrderBy(h=>h.Cost)){
                var b=new Button{Width=120,Height=32,Text=hero.Cost+"  "+hero.Name};
                b.Click+=(s,e)=>{try{Record(hero.Name);Schedule();dialog.Text="已添加 "+hero.Name;}catch(Exception ex){dialog.Text=ex.Message;}};
                grid.Controls.Add(b);
            }
            dialog.ShowDialog(this);
        }
    }
    void Help(){
        SetLive(false);
        MessageBox.Show(this,
          "把助手放到游戏所在屏幕，使用窗口或无边框模式。点击框选后会隐藏约 1.4 秒，再依次拖框选第 1、5 格英雄名和金币。分辨率、窗口或界面位置变化后请重新框选。仅保存框选坐标。\n\n"+
          "输入人口和全部持有棋子，点击开始监测。每约 0.4 秒读一次画面，连续两次一致再计算。? 表示不认识，- 可能为空位或漏读。暂停后可手动更正。\n\n"+
          "自动记录默认关闭。开启后仅当一格变空且金币恰好扣除对应费用才记牌。连续购买、售卖、升级及特殊费用请手动核对。输入时可用英雄列表。\n\n"+
          "按生命值 × (1 + 双抗均值 ÷ 100) ÷ 1000 + 秒均普攻计算值 ÷ 60，每档羁绊加 1.8，每花 1 金扣 0.15，每损失一档利息扣 0.6。利息每十金一档，最多五档。备战席按 9 格，阿卡丽两形态分开，费用按表中费用列。仅比较当前商店和持有棋子。",
          "离线助手 · 使用说明");
    }
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [STAThread]public static void Main(){
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Season.Load();
        Application.Run(new Assistant());
    }
}
