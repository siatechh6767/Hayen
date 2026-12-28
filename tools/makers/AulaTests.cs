using System;using System.Linq;using Hayen;
static class AulaTests{
 public static readonly Device[] Devices={new SimAula().Device};
 static bool Cell(Core c,int level,bool? on){return c.MsPower!=null&&c.MsPower.Percent==level&&c.MsPower.Charging==on;} static bool Bare(Core c){return c.Ms!=null&&c.MsPower==null&&c.Base.DPI==800;}
 public static void Run(Action<string,bool> Ok){
  var x=new SimAula();var c=MakerTests.Make(x);Ok("AULA SC590 Pro: read",c.Info.Name=="AULA SC590 Pro"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Max==12000&&!c.MsTrusted);Ok("AULA SC590 Pro: request bytes, reading only",x.Log[0].StartsWith("06-00-00-81-00-00-00-00-03-00")&&x.Log.All(l=>l.Substring(9,1)=="8"));
  var s=(byte[])x.Stages.Clone();s[4]=38;MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=500;return p;});Ok("AULA SC590 Pro: written, other stages kept",!c.Bad&&c.Base.DPI==3200&&x.Rate==2&&x.Stages.SequenceEqual(s)&&x.Log.Any(l=>l.Substring(9,2)=="06"&&l.Substring(24,38)=="14-3F-02-03-00-26-00-12-00-25-00-4B-00"));
  foreach(int d in new[]{100,12000}){int v=d;MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("AULA SC590 Pro: "+d+" DPI",!c.Bad&&c.Base.DPI==d);}x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("AULA SC590 Pro: ignored change reported",c.Bad&&c.Base.DPI==12000);
  x=new SimAula();x.Stages[1]=6;c=MakerTests.Make(x);Ok("AULA SC590 Pro: sixth stage counts double",c.Base.DPI==20000&&c.Info.Max==20000&&c.Info.Min==200);
  x=new SimAula();Ok("AULA SC590 Pro: battery, nothing about charging",Cell(MakerTests.Make(x),80,null));x.Cell=0xD0;Ok("AULA SC590 Pro: battery without its top bit",Cell(MakerTests.Make(x),80,null));x.Cell=0x7F;Ok("AULA SC590 Pro: nonsense battery is not shown, the rest is",Bare(MakerTests.Make(x)));
  x=new SimAula{On=false};c=MakerTests.Make(x);Ok("AULA SC590 Pro: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("AULA SC590 Pro: wakes up",c.Ms!=null);x=new SimAula{Chip=3};c=MakerTests.Make(x);Ok("AULA SC590 Pro: another sensor is not shown",c.Ms==null&&c.Items[0].Url!=null);

 }
}
