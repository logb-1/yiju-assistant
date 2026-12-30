using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using Windows.Media.Ocr;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO;

class Scanner {
    const int Step=94,Width=810;
    OcrEngine engine;
    public static Rectangle[] Expand(Rectangle a,Rectangle b,Rectangle gold){
        if(b.Left<=a.Right || Math.Abs(a.Top-b.Top)>Math.Max(a.Height,b.Height))
            throw new Exception("请依次框选同一行第 1 格和第 5 格名称");
        var boxes=new Rectangle[6];
        for(int i=0;i<5;i++){
            boxes[i]=new Rectangle(a.Left+(b.Left-a.Left)*i/4,a.Top+(b.Top-a.Top)*i/4,
                a.Width+(b.Width-a.Width)*i/4,a.Height+(b.Height-a.Height)*i/4);
        }
        boxes[5]=gold;
        return boxes;
    }
    public static Bitmap Grab(Rectangle rect){
        var image=new Bitmap(rect.Width,rect.Height,PixelFormat.Format32bppArgb);
        try{
            using(var g=Graphics.FromImage(image))
                g.CopyFromScreen(rect.Location,Point.Empty,rect.Size);
            return image;
        }catch{image.Dispose();throw;}
    }
    public async Task<Reading> Read(Rectangle[] boxes,Bitmap sample=null){
        using(var sheet=new Bitmap(Width,Step*6,PixelFormat.Format32bppArgb)){
            var crops=new Bitmap[6];
            try{
                for(int i=0;i<6;i++)
                    crops[i]=sample==null?Grab(boxes[i]):sample.Clone(boxes[i],PixelFormat.Format32bppArgb);
                var answer=await ReadPass(sheet,crops,60).ConfigureAwait(false);
                foreach(int height in new[]{49,71,56}){
                    if(answer.Gold.HasValue && !answer.Cells.Contains("?"))break;
                    var retry=await ReadPass(sheet,crops,height).ConfigureAwait(false);
                    if(!answer.Gold.HasValue)answer.Gold=retry.Gold;
                    for(int i=0;i<5;i++)
                        if(answer.Cells[i]=="?" && retry.Cells[i]!="-")answer.Cells[i]=retry.Cells[i];
                }
                return answer;
            }finally{foreach(var c in crops)if(c!=null)c.Dispose();}
        }
    }
    async Task<Reading> ReadPass(Bitmap sheet,Bitmap[] crops,int target){
        bool[] ink=new bool[6];
        if(engine==null)engine=OcrEngine.TryCreateFromLanguage(new Language("zh-Hans"));
        if(engine==null)throw new Exception("Windows 未启用简体中文 OCR，可暂停后手填商店");
        {
            using(var font=new Font("Microsoft YaHei UI",35,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var g=Graphics.FromImage(sheet)){
                g.Clear(Color.Black);
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                for(int i=0;i<6;i++){
                    var box=crops[i].Size;
                    var src=crops[i];
                    {
                        double scale=Math.Min((double)target/box.Height,(Width-276.0)/box.Width);
                        int w=(int)(box.Width*scale),h=(int)(box.Height*scale);
                        // Flank short labels with fixed text so the OCR engine detects a line.
                        g.DrawString(i==5?"金币":"英雄",font,Brushes.White,target==60?14:38,i*Step+21);
                        g.DrawString("名称",font,Brushes.White,i==5?325:700,i*Step+21);
                        g.DrawImage(src,new Rectangle(135,i*Step+(Step-h)/2,w,h));
                    }
                }
            }
            var region=sheet.LockBits(new Rectangle(Point.Empty,sheet.Size),ImageLockMode.ReadOnly,sheet.PixelFormat);
            var bytes=new byte[region.Stride*sheet.Height];
            try{Marshal.Copy(region.Scan0,bytes,0,bytes.Length);}
            finally{sheet.UnlockBits(region);}
            // Suppress dark artwork behind the bright name labels.
            for(int i=0;i<bytes.Length;i+=4){
                int value=(bytes[i]*11+bytes[i+1]*59+bytes[i+2]*30)/100;
                byte gray=(byte)Math.Max(0,Math.Min(255,(210-value)*2));
                bytes[i]=bytes[i+1]=bytes[i+2]=gray;
                bytes[i+3]=255;
            }
            for(int i=0;i<6;i++){
                int dark=0;
                for(int y=i*Step;y<(i+1)*Step;y++)
                    for(int x=135;x<670;x++)
                        if(bytes[(y*Width+x)*4]<90)dark++;
                if(dark>90)ink[i]=true;
            }
            using(var bitmap=new SoftwareBitmap(BitmapPixelFormat.Bgra8,Width,Step*6,BitmapAlphaMode.Ignore)){
                bitmap.CopyFromBuffer(bytes.AsBuffer());
                var result=await engine.RecognizeAsync(bitmap).AsTask().ConfigureAwait(false);
                var rows=Enumerable.Repeat("",6).ToArray();
                foreach(var word in result.Lines.SelectMany(l=>l.Words).OrderBy(w=>w.BoundingRect.X)){
                    var rect=word.BoundingRect;
                    int index=(int)((rect.Y+rect.Height/2)/Step);
                    if(index<6 && rect.X>=121 && rect.X<(index==5?315:680))rows[index]+=word.Text;
                }
                var cells=new string[5];
                for(int i=0;i<5;i++){
                    string s=Regex.Replace(rows[i],@"[\s·•・]+","");
                    var hero=Season.All.Keys.FirstOrDefault(name=>name.Replace("·","")==s);
                    cells[i]=hero??(s=="" && !ink[i]?"-":"?");
                }
                int coins;
                bool ok=Regex.IsMatch(rows[5],@"^\d{1,3}$") && int.TryParse(rows[5],out coins);
                return new Reading{Cells=cells,Gold=ok?(int?)int.Parse(rows[5]):null};
            }
        }
    }
}

class Picker:Form {
    readonly string[] prompts={"第 1 格英雄名","第 5 格英雄名","金币数字"};
    readonly Rectangle[] selected=new Rectangle[3];
    int stage;
    Point origin;
    Rectangle drag;
    bool drawing;
    public Rectangle[] Boxes;
    public Picker(Rectangle area){
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        Bounds=area;
        Cursor=Cursors.Cross;
        TopMost=true;
        DoubleBuffered=true;
        KeyPreview=true;
        Font=new Font("Microsoft YaHei UI",13);
        // A frozen local frame keeps text stationary during all three selections.
        BackgroundImage=Scanner.Grab(area);
        BackgroundImageLayout=ImageLayout.None;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();if(e.KeyCode==Keys.Back && stage>0){stage--;Invalidate();}};
        MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){drawing=true;origin=e.Location;drag=Rectangle.Empty;}};
        MouseMove+=(s,e)=>{if(drawing){drag=Box(e.Location);Invalidate();}};
        MouseUp+=Finish;
    }
    Rectangle Box(Point end){
        return Rectangle.Intersect(ClientRectangle,Rectangle.FromLTRB(Math.Min(origin.X,end.X),
          Math.Min(origin.Y,end.Y),Math.Max(origin.X,end.X),Math.Max(origin.Y,end.Y)));
    }
    void Finish(object sender,MouseEventArgs e){
        if(!drawing)return;
        drawing=false;
        drag=Box(e.Location);
        if(drag.Width<7 || drag.Height<7 || drag.Width>800 || drag.Height>220){Invalidate();return;}
        selected[stage++]=drag;
        if(stage==3){
            try{
                Boxes=Scanner.Expand(selected[0],selected[1],selected[2]);
                foreach(int i in Enumerable.Range(0,6))Boxes[i].Offset(Location);
                DialogResult=DialogResult.OK;
            }catch(Exception ex){stage=0;MessageBox.Show(this,ex.Message);}
        }
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(stage>=3)return;
        var g=e.Graphics;
        using(var pen=new Pen(Color.Aquamarine,3)){
            for(int i=0;i<stage;i++)g.DrawRectangle(pen,selected[i]);
            if(stage==2 && selected[1].Left>selected[0].Right){
                for(int i=1;i<4;i++){
                    var r=selected[0];r.Offset((selected[1].Left-r.Left)*i/4,(selected[1].Top-r.Top)*i/4);
                    g.DrawRectangle(Pens.Gold,r);
                }
            }
            if(drawing)g.DrawRectangle(pen,drag);
        }
        int y=PointToClient(MousePosition).Y<110?Height-102:16;
        g.FillRectangle(Brushes.MidnightBlue,14,y,Math.Min(920,Width-28),78);
        g.DrawString((stage+1)+"/3   框选"+prompts[stage]+"     退格重画  ·  Esc 取消",Font,Brushes.Aquamarine,26,y+5);
        g.DrawString(stage==2?"只框数字，留出三位数宽度，避开图标。":"沿文字行拖框，留够长名字的宽度。两端框选相同位置和宽度，避开费用。",Font,Brushes.White,26,y+39);
    }
    protected override void Dispose(bool disposing){
        if(disposing && BackgroundImage!=null){BackgroundImage.Dispose();BackgroundImage=null;}
        base.Dispose(disposing);
    }
}
