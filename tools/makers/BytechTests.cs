using System;using System.Linq;using Hayen;
static class BytechTests{
 public static readonly Device[] Devices={new SimBytech().Device};
 static bool Cell(Core c,int level,bool? on){return c.MsPower!=null&&c.MsPower.Percent==level&&c.MsPower.Charging==on;} static bool Bare(Core c){return c.Ms!=null&&c.MsPower==null&&c.Base.DPI==800;}
 public static void Run(Action<string,bool> Ok){
  var x=new SimBytech();var c=MakerTests.Make(x);Ok("IPI Float 88: read, shown only",c.Info.Name=="IPI Float 88"&&c.Base.DPI==800&&c.Base.Polling==8000&&c.Base.LOD==1&&c.Base.Motion&&c.Base.Snap&&!c.Base.Hyper&&c.Info.View);
  Ok("IPI Float 88: request bytes",x.Log[0]=="03-E9-50-00-0A-4F-40-00"&&x.Log[1]=="03-E0-50-00-00-4F-41-00");x.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=1000;return p;});Ok("IPI Float 88: nothing is ever written",x.Log.All(l=>l.Substring(6,5)=="50-00")&&x.Stages[1]==15);
  x=new SimBytech{Stage=0x56};c=MakerTests.Make(x);Ok("IPI Float 88: stage across both parts",c.Base.DPI==6400);x=new SimBytech{Stage=0x66};c=MakerTests.Make(x);Ok("IPI Float 88: high value stored as it is",c.Base.DPI==42000);x=new SimBytech{Pid=0x1015};c=MakerTests.Make(x);Ok("IPI Float 88: the cable has its own rate",c.Base.Polling==125);
  x=new SimBytech();Ok("IPI Float 88: battery, request bytes",Cell(MakerTests.Make(x),82,null)&&x.Log.Contains("03-22-50-00-02-4F-81-00"));x.Cell=0xE4;Ok("IPI Float 88: battery full",Cell(MakerTests.Make(x),100,null));x.Cell=0xD2;Ok("IPI Float 88: nonsense battery is not shown, the rest is",Bare(MakerTests.Make(x)));
  x=new SimBytech{On=false};c=MakerTests.Make(x);Ok("IPI Float 88: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("IPI Float 88: wakes up",c.Ms!=null);x=new SimBytech{Stage=0};c=MakerTests.Make(x);Ok("IPI Float 88: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url==null);
  x=new SimBytech();c=MakerTests.Make(x);Ok("IPI Float 88: extra settings shown",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"mode","glass","debounce","sleep"})&&c.Base.Ask("mode",9)==0&&c.Base.Ask("glass",9)==0&&c.Base.Ask("debounce",9)==2&&c.Base.Ask("sleep",9)==120&&c.Info.View);x=new SimBytech{Flags=0x82,Bounce=61,Rest=0};c=MakerTests.Make(x);Ok("IPI Float 88: game mode, glass, odd times not offered",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"mode","glass"})&&c.Base.Ask("mode",9)==2&&c.Base.Ask("glass",9)==1&&!c.Base.Motion);
 }
}
