using System;
using System.Drawing;
using System.Linq;
using System.Diagnostics;
class Series{
 static void Main(){
  Season.Load();
  var heroes=Season.All.Values.ToArray();
  var p=Season.Parse("伊莉丝 伊莉丝 纳尔 纳尔 凯南 凯南 妮蔻 妮蔻 凯隐 凯隐 佐伊 佐伊 卡特琳娜");
  var result=new Planner(4,29,new[]{heroes[6],heroes[0]}).Solve(p);
  Console.WriteLine("full bench "+string.Join(",",result.Slots));
  if(result.Slots.First()!=1)throw new Exception("order");
  var one=new Reading{Cells=new[]{"纳尔","妮蔻","伊莉丝","-","-"},Gold=32};
  var two=new Reading{Cells=new[]{"-","-","伊莉丝","-","-"},Gold=31};
  var roll=new Reading{Cells=new[]{"凯南","妮蔻","伊莉丝","-","-"},Gold=30};
  if(Reading.Bought(one,two)!=-1||Reading.Bought(one,roll)!=-1)throw new Exception("invalid buy");
  var boxes=Scanner.Expand(new Rectangle(18,20,170,27),new Rectangle(818,20,170,27),new Rectangle(490,82,62,30));
  var scanner=new Scanner();
  var timer=Stopwatch.StartNew();
  var hits=0;var coins=0;var errors=0;
  for(int n=0;n<19;n++){
   using(var img=new Bitmap(1000,125))
   using(var g=Graphics.FromImage(img))
   using(var f=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel)){
     g.Clear(Color.FromArgb(35,42,58));
     for(int i=0;i<5 && n*5+i<94;i++)
       g.DrawString(heroes[n*5+i].Name,f,Brushes.White,boxes[i].Left+3,boxes[i].Top+2);
     var gold=n<10?n:n*6;
     g.DrawString(gold.ToString(),f,Brushes.Gold,boxes[5].Left+3,boxes[5].Top+2);
     var r=scanner.Read(boxes,img).Result;
     if(r.Gold==gold)coins++;
     else Console.WriteLine("Gold "+gold+" => "+r.Gold);
     for(int i=0;i<5 && n*5+i<94;i++){
        var h=heroes[n*5+i];
        if(r.Cells[i]==h.Name)hits++;
        else {if(r.Cells[i]!="?" && r.Cells[i]!="-")errors++;Console.Write(h.Name+"→"+r.Cells[i]+" ");}
     }
   }
  }
  Console.WriteLine("\nCorrect "+hits+"/94, wrong matches "+errors+", gold "+coins+"/19, duration "+timer.ElapsedMilliseconds);
 }
}
