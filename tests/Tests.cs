using System;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
class Tests{
 static void Check(bool test){if(!test)throw new Exception("failed");}
 static void Main(){
  Season.Load();
  var heroes=Season.All.Values.ToArray();
  var pool=Season.Parse("伊莉丝2 伊莉丝2 伊莉丝 伊莉丝");
  Check(Season.Add(pool,heroes[0]).Single().Stars==3);
  var sw=Stopwatch.StartNew();
  var plan=new Planner(9,60,heroes.Skip(18).Take(5).ToArray()).Solve(heroes.Take(13).Select(h=>new Piece(h)).ToList());
  Console.WriteLine("13 held 9 field: "+sw.ElapsedMilliseconds+"ms");
  Check(plan.Board.Length==9);
  Check(new Planner(4,0,heroes.Take(5).ToArray()).Solve(pool).Cost==0);
  var boxes=Scanner.Expand(new Rectangle(18,20,165,28),new Rectangle(818,20,165,28),new Rectangle(490,82,60,30));
  var scanner=new Scanner();
  var names=new[]{"伊莉丝","纳尔","卡特琳娜","凯隐","凯南","32"};
  using(var img=new Bitmap(1000,125))
  using(var g=Graphics.FromImage(img))
  using(var f=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel)){
   g.Clear(Color.FromArgb(35,42,58));
   for(int i=0;i<6;i++)g.DrawString(names[i],f,Brushes.White,boxes[i].Left+3,boxes[i].Top+2);
   sw.Restart();
   var before=scanner.Read(boxes,img).Result;
   Console.WriteLine(before.Key+"  "+sw.ElapsedMilliseconds+"ms");
   g.FillRectangle(Brushes.Black,boxes[0]);
   g.FillRectangle(Brushes.Black,boxes[5]);
   g.DrawString("31",f,Brushes.Gold,boxes[5].Left+3,boxes[5].Top+2);
   sw.Restart();
   var after=scanner.Read(boxes,img).Result;
   Console.WriteLine(after.Key+"  "+sw.ElapsedMilliseconds+"ms");
   Check(Reading.Bought(before,after)==0);
   Check(before.Cells.SequenceEqual(names.Take(5)));
  }
 }
}
