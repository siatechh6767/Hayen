using System;using System.Linq;using Hayen;
static class GWolvesTests{
 public static readonly Device[] Devices={new SimGWolves().Device,new SimGWolves{Pid=0x3854}.Device,new SimGWolves{Pid=0x2717}.Device,new SimGWolves{Pid=0x3808}.Device};
 public static void Run(Action<string,bool> Ok){int pace=MouseSession.Pace;MouseSession.Pace=0;try{
  var s=new SimGWolves();var c=MakerTests.Make(s);Ok("G-Wolves HTX Ultra: read",c.Info.Name=="G-Wolves HTX Ultra"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Base.Motion&&!c.Base.Hyper&&c.Info.Safe&&c.Info.Rates.Length==7);
  // command 8, row 0, two bytes: 8+8+2=0x12, and 0x55-0x12=0x43
  Ok("G-Wolves HTX Ultra: request bytes, reading only",s.Log[0]=="08-00-00-00-02-00-00-00-00-00-00-00-00-00-00-43"&&s.Log.All(l=>l.StartsWith("08")||l.StartsWith("04")));var was=(byte[])s.Memory.Clone();
  MakerTests.Put(c,p=>{p.DPI=20000;p.Polling=8000;p.LOD=0;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});var diff=Enumerable.Range(0,256).Where(i=>was[i]!=s.Memory[i]).ToArray();
  // 20000/50-1=399=0x18F: low 8F, high 1 at bits 2 and 6
  Ok("G-Wolves HTX Ultra: written, everything else kept",!c.Bad&&c.Base.DPI==20000&&c.Base.Polling==8000&&c.Base.LOD==0&&s.Log.Contains("07-00-00-10-04-8F-8F-44-F3-00-00-00-00-00-00-DD")&&s.Memory[0]==64&&s.Memory[10]==3&&diff.SequenceEqual(new[]{0,1,10,11,16,17,18,19,0xAB,0xAC,0xAF,0xB0,0xB1,0xB2}));
  foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("G-Wolves HTX Ultra: "+v+" DPI",!c.Bad&&c.Base.DPI==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("G-Wolves HTX Ultra: ignored change reported",c.Bad&&c.Base.DPI==26000);
  s=new SimGWolves();s.Memory[17]=16;s.Memory[19]=0x36;c=MakerTests.Make(s);s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("G-Wolves HTX Ultra: different X and Y left alone",c.Bad&&s.Log.All(l=>l.StartsWith("08")));
  s=new SimGWolves();s.Memory[19]=0;c=MakerTests.Make(s);Ok("G-Wolves HTX Ultra: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  s=new SimGWolves{Pid=0x3854,Number=9,On=false};c=MakerTests.Make(s);Ok("G-Wolves receiver: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;c.Poll().Wait();Ok("G-Wolves receiver: wakes, names the mouse",c.Info.Name=="G-Wolves Fenrir Pro"&&!c.Info.Safe);
  s.Number=5;c=MakerTests.Make(s);Ok("G-Wolves receiver: HTX Ultra confirmed",c.Info.Name=="G-Wolves HTX Ultra"&&c.Info.Safe);s.Number=3;c=MakerTests.Make(s);Ok("G-Wolves receiver: unknown mouse left alone",c.Ms==null&&c.Items[0].Url!=null&&s.Log.All(l=>!l.StartsWith("07")));

  s=new SimGWolves{Pid=0x2717};c=MakerTests.Make(s);Ok("G-Wolves HTX Mini: read",c.Info.Name=="G-Wolves HTX Mini"&&c.Info.Safe&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Lods.Length==2&&c.Info.Rates.Last()==8000&&c.Info.Toggles.Length==0);
  Ok("G-Wolves HTX Mini: request bytes, reading only",s.Log[0]=="00-00-02-0A-01-81-01-07-00-00-00-00-00-00-00-00-00-00-00-00"&&s.Log[2]=="00-02-82-01-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"&&s.Log.All(l=>{var b=l.Split('-').Select(x=>Convert.ToInt32(x,16)).ToArray();return (b[1]==0?b[5]:b[2])>=0x80;}));
  MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=4000;p.LOD=1;return p;});Ok("G-Wolves HTX Mini: written, other stages kept",!c.Bad&&s.Dpi==1600&&s.DpiY==1600&&s.Rate==64&&s.Lod==2&&s.Others[0]==400&&s.Others[2]==3200&&s.Log.Contains("00-00-02-1E-01-01-01-03-01-90-01-90-06-40-06-40-0C-80-0C-80")&&s.Log.Contains("00-02-02-01-40-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"));
  foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("G-Wolves HTX Mini: "+v+" DPI",!c.Bad&&s.Dpi==v);}s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("G-Wolves HTX Mini: ignored change reported",c.Bad&&c.Base.DPI==26000);
  s=new SimGWolves{Pid=0x2717,On=false};c=MakerTests.Make(s);Ok("G-Wolves HTX Mini: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;c.Poll().Wait();Ok("G-Wolves HTX Mini: wakes",c.Base.DPI==800);s.Dpi=0;c=MakerTests.Make(s);Ok("G-Wolves HTX Mini: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  s=new SimGWolves{Pid=0x3508,Rate=64,Lod=7};c=MakerTests.Make(s);Ok("G-Wolves Fenrir on its cable: 1000 Hz at most, 0.7 mm",c.Base.Polling==1000&&c.Info.Rates.Last()==1000&&c.Info.Lods.Length==3&&c.Base.LOD==0&&!c.Info.Safe);Ok("G-Wolves: receivers told apart",MakerTests.Make(new SimGWolves{Pid=0x5807}).Info.Rates.Last()==4000&&MakerTests.Make(new SimGWolves{Pid=0x5803}).Info.Rates.Last()==1000);

  s=new SimGWolves{Pid=0x3808,Rate=16,Lod=0x87};c=MakerTests.Make(s);Ok("G-Wolves HTM Plus: read",c.Info.Name=="G-Wolves HTM Plus"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Max==30000&&!c.MsTrusted);
  MakerTests.Put(c,p=>{p.DPI=30000;p.Polling=8000;p.LOD=2;return p;});Ok("G-Wolves HTM Plus: written, other stages kept",!c.Bad&&s.Dpi==30000&&s.Rate==128&&s.Lod==2&&s.Others[0]==400&&s.Others[2]==3200&&s.Log.Contains("00-00-02-02-01-00-01-80-00-00-00-00-00-00-00-00-00-00-00-00")&&s.Log.Contains("00-00-02-02-01-08-01-02-00-00-00-00-00-00-00-00-00-00-00-00"));
  // memory rows: command 4, 8+4=0x0C, 0x55-0x0C=0x49. Before that kind: length 2, 8F, 1 through a receiver. Later: 2, length 2, group 0, 83
  foreach(var t in new[]{new{P=0x3619,B="04-00-00-00-00-00-00-00-00-00-00-00-00-00-00-49"},new{P=0x3854,B="04-00-00-00-00-00-00-00-00-00-00-00-00-00-00-49"},new{P=0x3517,B="00-02-8F-01-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"},new{P=0x3508,B="00-02-8F-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"},new{P=0x3617,B="00-00-02-02-00-83-00-00-00-00-00-00-00-00-00-00-00-00-00-00"}}){
   string n="G-Wolves "+t.P.ToString("x4")+" battery: ";s=new SimGWolves{Pid=t.P};c=MakerTests.Make(s);Ok(n+"level, bytes",c.MsPower!=null&&c.MsPower.Percent==82&&c.MsPower.Charging==false&&s.Log.Count(l=>l==t.B)==1);
   s.Plug=1;s.Cell=100;c=MakerTests.Make(s);Ok(n+"charging",c.MsPower!=null&&c.MsPower.Percent==100&&c.MsPower.Charging==true);s.Plug=7;c=MakerTests.Make(s);Ok(n+"unknown state",c.MsPower!=null&&c.MsPower.Charging==null);
   foreach(int v in new[]{0,101,255}){s.Cell=v;c=MakerTests.Make(s);Ok(n+v+" is not shown, DPI is",c.MsPower==null&&c.Base.DPI==800);}}
  Ok("G-Wolves: "+GWolvesTable.Count+" USB numbers",GWolvesTable.Count==63);
 }finally{MouseSession.Pace=pace;}}
}
