// DURGOD K100: recognised, never written to, official page offered.
using System;using System.Linq;using Hayen;
static class DurgodHallTests{
 public static readonly Device[] Devices={new SimDurgodKeys().Device};
 public static void Run(Action<string,bool> Ok){
  var s=new SimDurgodKeys();var c=HallTests.Make(s);
  Ok("K100: recognised by name, page offered",c.Kb==null&&c.Items.Count==1&&c.Items[0].Name=="DURGOD K100"&&!c.Items[0].Ready&&c.Items[0].Url=="https://www.durgod.com/");
  c.Trust().Wait();c.ApplySwitches().Wait();c.Scan().Wait();Ok("K100: not even opened",s.Opened==0&&s.Log.Count==0);
  s=new SimDurgodKeys{Name="MK2087HERGB"};c=HallTests.Make(s);Ok("K100: another board with this USB number keeps its own name",c.Kb==null&&c.Items[0].Name=="MK2087HERGB"&&s.Opened==0);
  Func<Action<Device>,bool> owned=f=>{var d=new SimDurgodKeys().Device;f(d);return DurgodHalls.List[0].Owns(d);};
  Ok("K100: page, product and vendor must match",owned(d=>{})&&!owned(d=>d.Page=0xFF00)&&!owned(d=>d.Product=0x3F01)&&!owned(d=>d.Vendor=0x0417)&&!owned(d=>d.Output=0));
 }}
