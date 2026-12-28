using System;using System.Linq;using Hayen;
static class EightBitDoTests{
 public static readonly Device[] Devices={new SimEightBitDo().Device};
 static string Pad(string s){while(s.Length<71)s+="-00";return s;}
 public static void Run(Action<string,bool> Ok){
  var s=new SimEightBitDo();var c=MakerTests.Make(s);Ok("8BitDo R8: read",c.Info.Name=="8BitDo Retro R8 Mouse"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Rates.SequenceEqual(new[]{125,500,1000,2000})&&c.Info.Lods.Length==2&&c.Info.Max==26000&&!c.MsTrusted);
  Ok("8BitDo R8: only known questions on connect",s.Log[0]==Pad("06-03-0A-01")&&s.Log.Skip(1).All(l=>new[]{Pad("06-03-0A-01"),Pad("01-06-12-01"),Pad("01-06-28-01"),Pad("01-06-28-01-01"),Pad("01-06-0D-01"),Pad("01-06-26-01")}.Contains(l)));
  s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=3000;p.Polling=500;p.LOD=1;return p;}); // 3000 = 0BB8; the other values are 0190, 0640 and 0C80
  Ok("8BitDo R8: written",!c.Bad&&s.X.SequenceEqual(new[]{400,3000,1600,3200,0,0})&&s.Y.SequenceEqual(s.X)&&s.Mask==0x0F&&s.Stage==1&&s.Rate==1&&s.Lod==2&&s.Rates.SequenceEqual(new[]{125,500,1000,2000,0,0}));
  Ok("8BitDo R8: exact bytes",s.Log.Where(l=>l.StartsWith("01")&&l.Substring(9,2)=="04").SequenceEqual(new[]{"01-06-0D-04-04-01-00-00-00-00-7D-00-F4-01-E8-03-D0-07","01-06-26-04-02","01-06-28-04-00-0F-90-01-B8-0B-40-06-80-0C","01-06-28-04-01-0F-90-01-B8-0B-40-06-80-0C","01-06-12-04-06-01-B8-0B"}.Select(Pad)));
  foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("8BitDo R8: "+v+" DPI",!c.Bad&&c.Base.DPI==v&&s.X[1]==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("8BitDo R8: ignored change reported",c.Bad&&c.Base.DPI==26000);
  s=new SimEightBitDo{On=false};c=MakerTests.Make(s);Ok("8BitDo R8: asleep, only the receiver is asked",c.Ms==null&&c.Items[0].Asleep&&s.Log.All(l=>l==Pad("06-03-0A-01")));s.On=true;s.Miss=1;c.Poll().Wait();Ok("8BitDo R8: wakes up, a missed question is repeated",c.Ms!=null&&c.Base.DPI==800);
  s=new SimEightBitDo{Y=new[]{400,1600,1600,3200,0,0}};c=MakerTests.Make(s);MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("8BitDo R8: different X and Y left alone",c.Bad&&s.X[1]==800&&s.Y[1]==1600);
  s=new SimEightBitDo{Lod=0};c=MakerTests.Make(s);Ok("8BitDo R8: unknown height is not offered",c.Ms!=null&&c.Info.Lods==null);
  Ok("8BitDo R8: nonsense not shown",MakerTests.Make(new SimEightBitDo{Stage=5}).Ms==null&&MakerTests.Make(new SimEightBitDo{Rate=5}).Ms==null&&MakerTests.Make(new SimEightBitDo{Shown=950}).Ms==null&&MakerTests.Make(new SimEightBitDo{Rates=new[]{1,2,3,0,0,0}}).Ms==null);
 }
}
