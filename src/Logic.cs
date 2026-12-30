using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

class Hero {
    public string Name;
    public int Cost;
    public int[] Tags;
    public double[] Power = new double[4];
    public int Index;
}

class Piece {
    public Hero Hero;
    public int Stars;
    public Piece(Hero hero,int stars=1){ Hero=hero; Stars=stars; }
    public override string ToString(){return Hero.Name+(Stars==1?"":Stars.ToString());}
    public string Label { get {return Hero.Name+(Stars==1?"":Stars+"★");} }
}

class Season {
    public static Dictionary<string,Hero> All=new Dictionary<string,Hero>();
    public static List<string> Traits=new List<string>();
    public static List<int[]> Levels=new List<int[]>();
    public static void Load(){
        var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("season.json");
        object[] data;
        using(var reader=new StreamReader(stream))
            data=(object[])new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
        var ids=new Dictionary<string,int>();
        foreach(var row in (Dictionary<string,object>)data[1]){
            var t=(object[])row.Value;
            ids.Add(row.Key,Traits.Count);
            Traits.Add((string)t[0]);
            Levels.Add(((object[])t[1]).Select(Convert.ToInt32).ToArray());
        }
        foreach(var row in (Dictionary<string,object>)data[0]){
            var h=(object[])row.Value;
            var hero=new Hero{Name=(string)h[0],Cost=(int)h[1],Index=All.Count,
                Tags=((object[])h[2]).Select(k=>ids[(string)k]).ToArray()};
            for(int star=1;star<=3;star++){
                var stats=(object[])((Dictionary<string,object>)h[3])[star.ToString()];
                var a=stats.Select(Convert.ToDouble).ToArray();
                hero.Power[star]=a[0]*(1+(a[1]+a[2])/200)/1000+a[3]*a[4]/60;
            }
            All.Add(hero.Name,hero);
        }
    }
    public static List<Piece> Parse(string input){
        var list=new List<Piece>();
        foreach(var token in Regex.Split(input.Trim(),@"[\s,，、]+")){
            if(token.Length==0)continue;
            var name=Regex.Replace(token,@"[1-3]$","");
            Hero hero;
            if(!All.TryGetValue(name,out hero))throw new Exception("请核对 "+token+"，阿卡丽需注明 KDA 或真实伤害");
            list.Add(new Piece(hero,name==token?1:token.Last()-'0'));
        }
        if(list.GroupBy(x=>x.ToString()).Any(g=>g.Count()>=3 && g.First().Stars<3))
            throw new Exception("同星已有三张，请按合成后的星级填写");
        return list;
    }

    // Add one purchase and allow chain merges, even with a full bench.
    public static List<Piece> Add(List<Piece> owned,Hero hero){
        var result=new List<Piece>(owned);
        int star=1;
        while(star<3){
            var same=result.Where(p=>p.Hero==hero && p.Stars==star).Take(2).ToArray();
            if(same.Length<2)break;
            foreach(var p in same)result.Remove(p);
            star++;
        }
        result.Add(new Piece(hero,star));
        return result;
    }
}

class Plan {
    public double Score=double.NegativeInfinity;
    public int Cost;
    public Piece[] Board;
    public string[] Traits;
    public int[] Slots;
}

class Planner {
    readonly int cap,gold;
    readonly Hero[] shop;
    readonly int[] counts=new int[Season.Traits.Count],copies=new int[Season.All.Count];
    readonly Piece[] selected;
    readonly HashSet<int> visited=new HashSet<int>();
    readonly List<int> order=new List<int>();
    Plan best=new Plan();
    public Plan Save;
    public Planner(int cap,int gold,Hero[] shop){
        this.cap=cap; this.gold=gold; this.shop=shop;
        selected=new Piece[cap];
    }
    public Plan Solve(List<Piece> owned){
        if(owned.Count>cap+9)throw new Exception("棋子数超过人口及 9 个备战席，请核对");
        Search(owned,0,0);
        return best;
    }
    static int Interest(int coins){return Math.Min(5,coins/10);}
    void Search(List<Piece> pool,int mask,int cost){
        if(!visited.Add(mask))return;
        double penalty=.15*cost+.6*(Interest(gold)-Interest(gold-cost));
        Choose(pool,0,0,Math.Min(cap,pool.Count),-penalty,cost);
        if(mask==0)Save=best;
        for(int slot=0;slot<shop.Length;slot++){
            var h=shop[slot];
            int next=mask|(1<<slot);
            if(h==null || visited.Contains(next) || cost+h.Cost>gold)continue;
            var added=Season.Add(pool,h);
            if(added.Count>cap+9)continue;
            order.Add(slot);
            Search(added,next,cost+h.Cost);
            order.RemoveAt(order.Count-1);
        }
    }
    // Keep incremental trait counts while comparing all legal lineups.
    void Choose(List<Piece> pool,int start,int used,int size,double score,int cost){
        if(used==size){
            if(score<best.Score+1e-8 && !(Math.Abs(score-best.Score)<1e-8 && cost<best.Cost))return;
            var traits=new List<string>();
            for(int i=0;i<counts.Length;i++){
                int tier=Season.Levels[i].Where(t=>t<=counts[i]).DefaultIfEmpty(0).Max();
                if(tier>0)traits.Add(Season.Traits[i]+tier);
            }
            best=new Plan{Score=score,Cost=cost,Board=selected.Take(size).ToArray(),
                Traits=traits.ToArray(),Slots=order.ToArray()};
            return;
        }
        for(int i=start;i<=pool.Count-size+used;i++){
            var piece=pool[i];
            var h=piece.Hero;
            selected[used]=piece;
            double added=h.Power[piece.Stars];
            if(++copies[h.Index]==1){
                foreach(int tag in h.Tags){
                    counts[tag]++;
                    if(Array.IndexOf(Season.Levels[tag],counts[tag])>=0)added+=1.8;
                }
            }
            Choose(pool,i+1,used+1,size,score+added,cost);
            if(--copies[h.Index]==0)foreach(int tag in h.Tags)counts[tag]--;
        }
    }
}

class Reading {
    public string[] Cells;
    public int? Gold;
    public string Key {get{return string.Join("|",Cells)+":"+Gold;}}
    public static int Bought(Reading before,Reading after){
        if(before==null || !before.Gold.HasValue || !after.Gold.HasValue)return -1;
        int slot=-1;
        for(int i=0;i<5;i++){
            if(before.Cells[i]==after.Cells[i])continue;
            if(slot>=0 || !Season.All.ContainsKey(before.Cells[i]) || after.Cells[i]!="-")return -1;
            if(before.Gold-after.Gold!=Season.All[before.Cells[i]].Cost)return -1;
            slot=i;
        }
        return slot;
    }
}
