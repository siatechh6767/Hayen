// Glorious GMMK 3 HE family: recognised, sent to the official page, never spoken to.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class GloriousKeysHallTests{
 public static readonly Device[] Devices={new SimGloriousKeys().Device,new SimGloriousKeys(0xB33B).Device};
 public static void Run(Action<string,bool> Ok){
  var g3=new[]{0xE3D7,0xE3D8,0xE3D9,0xE3DA,0xE3DB,0xE3DC,0xE3DD,0xE3DE,0xE3DF,0xE3EC,0xE3ED,0xE3EE,0xE3EF,0xE3F0,0xE3F1,0xE3F2,0xE3F3,0xE3F4};
  var g37=new[]{0xB300,0xB301,0xB302,0xB303,0xB304,0xB305,0xB306,0xB307,0xB308,0xB310,0xB311,0xB312,0xB313,0xB315,0xB317,0xB319,0xB31A,0xB31B,0xB320,0xB321,0xB322,0xB323,0xB324,0xB325,0xB326,0xB327,0xB328,0xB330,0xB331,0xB332,0xB333,0xB335,0xB337,0xB339,0xB33A,0xB33B};
  bool found=true,quiet=true;foreach(int id in g3.Concat(g37)){var f=new SimGloriousKeys(id);var c=HallTests.Make(f);found&=c.Kb==null&&c.Items.Count==1&&!c.Items[0].Ready&&c.Items[0].Keyboard&&c.Items[0].Name.StartsWith("Glorious GMMK 3 ")&&c.Items[0].Url==GloriousKeysHalls.Url;c.Trust().Wait();c.ApplySwitches().Wait();c.SetRate(8000).Wait();quiet&=f.Touched==0;}
  Ok("GMMK 3 HE: all 54 numbers named, official page offered",found);Ok("GMMK 3 HE: never opened, nothing sent",quiet);
  Func<int,string> name=id=>GloriousKeysHalls.Named(new SimGloriousKeys(id).Device);
  Ok("GMMK 3 HE: names",name(0xE3DB)=="Glorious GMMK 3 Pro HE 75%"&&name(0xE3F4)=="Glorious GMMK 3 HE 100% (ISO)"&&name(0xB303)=="Glorious GMMK 3 Pro HE Wireless 65%"&&name(0xB339)=="Glorious GMMK 3 HE 65% (ISO)");
  Ok("GMMK 3 HE: exactly the listed numbers",Enumerable.Range(0xE000,0x1000).Count(i=>name(i)!=null)==18&&Enumerable.Range(0xB000,0x1000).Count(i=>name(i)!=null)==36);
  Func<Action<Device>,bool> owned=change=>{var d=new SimGloriousKeys().Device;change(d);return Hall.Of(d)!=null;};
  Ok("GMMK 3 HE: other interfaces, vendors and the plain GMMK 3 left alone",owned(d=>{})&&!owned(d=>d.Usage=1)&&!owned(d=>d.Page=0xFF60)&&!owned(d=>d.Vendor=0x320F)&&!owned(d=>d.Vendor=0x3794)&&!owned(d=>d.Product=0xE3C6)&&!owned(d=>d.Feature=0));
 }}
