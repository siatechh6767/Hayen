using System;using System.Linq;using Hayen;
static class XiaomiTests{
 public static readonly Device[] Devices={new SimXiaomi().Device};
 public static void Run(Action<string,bool> Ok){
  var s=new SimXiaomi();var c=MakerTests.Make(s);Ok("Xiaomi: read",c.Info.Name=="Xiaomi Mi Gaming Mouse"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Max==7200&&c.Info.Lods==null&&!c.MsTrusted);Ok("Xiaomi: only questions on connect",s.Log[0]=="4D-C2-00-00-00-00-00-00-00-00-00-00"&&s.Log.All(l=>l.StartsWith("4D-C2")||l.StartsWith("4D-C4")||l.StartsWith("4D-90")));
  MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=125;return p;});Ok("Xiaomi: written, other stages kept",!c.Bad&&s.Stages.SequenceEqual(new byte[]{2,32,32,48,96})&&s.Active==1&&s.Rate==8&&s.Log.Contains("4D-C1-02-20-20-30-60-01-00-05-00-00")&&s.Log.Contains("4D-C3-08-00-00-00-00-00-00-00-00-00"));
  foreach(int v in new[]{50,7200}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Xiaomi: "+v+" DPI",!c.Bad&&c.Base.DPI==v&&s.Stages[1]==v/50);}
  foreach(int v in new[]{250,500,1000}){MakerTests.Put(c,p=>{p.Polling=v;return p;});Ok("Xiaomi: "+v+" Hz",!c.Bad&&s.Rate==1000/v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Xiaomi: ignored change reported",c.Bad&&c.Base.DPI==7200);
  s=new SimXiaomi{Stages=new byte[]{8,16,32,0,0}};c=MakerTests.Make(s);s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Xiaomi: list with empty stages is not written",c.Bad&&!s.Log.Any(l=>l.StartsWith("4D-C1")));MakerTests.Put(c,p=>{p.Polling=500;return p;});Ok("Xiaomi: the rate still works then",!c.Bad&&s.Rate==2);
  Ok("Xiaomi: nonsense not shown",MakerTests.Make(new SimXiaomi{Rate=3}).Ms==null&&MakerTests.Make(new SimXiaomi{Active=7}).Ms==null&&MakerTests.Make(new SimXiaomi{Stages=new byte[5]}).Ms==null);Ok("Xiaomi: no answer",MakerTests.Make(new SimXiaomi{On=false}).Ms==null);
  s=new SimXiaomi();Ok("Xiaomi: battery, does not say whether it charges",Power.Of(88).Same(MakerTests.Make(s).MsPower)&&s.Log.Contains("4D-90-00-00-00-00-00-00-00-00-00-00"));foreach(int v in new[]{0,180}){c=MakerTests.Make(new SimXiaomi{Cell=v});Ok("Xiaomi: battery "+v+" not shown, the rest is",c.MsPower==null&&c.Base.DPI==800);}
  var d=s.Device;d.Product=0x500B;Ok("Xiaomi: receiver left alone",Maker.Of(d)==null);
 }
}
