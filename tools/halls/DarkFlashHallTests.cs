// darkFlash EZ68: values cannot be read, only the actuation depth is sent.
using System;using System.Linq;using Hayen;
static class DarkFlashHallTests{
 public static readonly Device[] Devices={new SimEzKeys().Device};
 public static void Run(Action<string,bool> Ok){
  var s=new SimEzKeys();var c=HallTests.Make(s);
  Ok("EZ68: found, 68 keys drawn",c.Kb!=null&&c.Def.Name=="darkFlash EZ68"&&c.Def.Keys.Count==68&&c.Def.Keys.Select(k=>k.Col).Distinct().Count()==68&&c.Def.Keys.Count(k=>k.Label=="Fn")==1);
  Ok("EZ68: connecting only asks for the lighting record",s.Log.Count>0&&s.Log.All(x=>x=="AA-01-16-CB-00")&&s.Bad==0);
  Ok("EZ68: honest about unknown values, only depth offered",!c.MagKnown&&!c.Mag.Reads&&!c.Mag.HasRapid&&c.Mag.MaxPairs==0&&c.Board.Zones.Count==0&&c.Board.Rates.Length==0&&!c.Board.Remap&&c.Board.Url=="https://www.darkflash.com/");
  s.Log.Clear();c.ApplySwitches().Wait();Ok("EZ68: asks the owner first",!c.Trusted&&s.Log.Count==0);
  c.Trust().Wait();string asked="";c.Ask=(h,t,o)=>{asked=t;return System.Threading.Tasks.Task.FromResult(false);};c.ApplySwitches().Wait();Ok("EZ68: warns, and cancel sends nothing",asked.Contains("읽을 수 없습니다")&&s.Log.Count==0);c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(true);
  HallTests.Put(c,new[]{"W"},t=>{t.Act=1010;return t;});
  Ok("EZ68: first time sends every key and saves",s.Depth[18]==101&&c.Def.Keys.All(k=>k.Col==18||s.Depth[k.Col]==150)&&s.Saved.SequenceEqual(s.Depth)&&s.Log.Count(x=>x.Contains("-9C-"))==3&&s.Log.Last().StartsWith("AA-01-80-")&&s.Bad==0&&!c.Bad&&c.MagKnown);
  Ok("EZ68: places without a key are left alone",new[]{14,15,30,31,45,46,47,63,67,69,73,74}.All(i=>s.Depth[i]==120));
  s.Log.Clear();HallTests.Put(c,new[]{"A"},t=>{t.Act=200;return t;});Ok("EZ68: later only the changed key",s.Log.Count==3&&s.Log[1]=="AA-02-9C-8C-21-14"&&s.Depth[33]==20&&s.Depth[18]==101&&s.Saved[33]==20);
  s.Log.Clear();c.ApplySwitches().Wait();Ok("EZ68: no change, nothing sent",s.Log.Count==0);
  c.EditTune(t=>{t.Act=9000;t.Rapid=true;return t;});Ok("EZ68: depth stays in range",c.Shown.Act==2000||!c.MagDirty);c.ResetSwitches();
  s=new SimEzKeys();c=HallTests.Make(s);HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;return t;});var old=(byte[])s.Depth.Clone();s.FailAt=4;HallTests.Put(c,c.Def.Keys.Select(k=>k.Label).ToArray(),t=>{t.Act=300;return t;});Ok("EZ68: failure half way sends the last values again",c.Bad&&s.Depth.SequenceEqual(old)&&s.Saved.SequenceEqual(old));
  Ok("EZ68: mode, remap, lighting and other orders never sent",s.Log.All(x=>new[]{"16","9C"}.Contains(x.Substring(6,2))||x.StartsWith("AA-01-80-")&&x.EndsWith("-02")));
  s=new SimEzKeys{Name="AT32 HID"};c=HallTests.Make(s);Ok("EZ68: another product with this number is not touched",c.Kb==null&&s.Log.Count==0&&!s.Device.IsHall);
  s=new SimEzKeys{Name="AFGVK 68"};c=HallTests.Make(s);Ok("AFGVK 68 found",c.Kb!=null&&c.Def.Name=="AFGVK 68");
  s=new SimEzKeys{Size=4};c=HallTests.Make(s);Ok("EZ68: wrong answer, no control, page offered",c.Kb==null&&c.Items[0].Url=="https://www.darkflash.com/"&&s.Log.All(x=>x.Contains("-16-")));
  s=new SimEzKeys{Mute=true};c=HallTests.Make(s);Ok("EZ68: silence, no control",c.Kb==null&&s.Log.All(x=>x.Contains("-16-")));
  bool stopped=false;var k2=HallTests.Make(new SimEzKeys());try{var w=k2.MagBase.Copy();w.Tunes[0].Act=2560;k2.Mag.Write(null,null,w,null);}catch(Exception e){stopped=e.Message=="Invalid value";}Ok("EZ68: the driver itself refuses values out of range",stopped);
 }}
