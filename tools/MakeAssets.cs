// Generates every bitmap in /assets: backdrop, logo and icon.
using System;using System.Collections.Generic;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.IO;using System.Runtime.InteropServices;
static class MakeAssets{
 static float[] Blur(float[] a,int w,int h,int r,int passes){
  var b=new float[a.Length];
  for(int k=0;k<passes;k++){
   for(int y=0;y<h;y++){double s=0;for(int i=-r;i<=r;i++)s+=a[y*w+Math.Max(0,Math.Min(w-1,i))];for(int x=0;x<w;x++){b[y*w+x]=(float)(s/(2*r+1));s+=a[y*w+Math.Min(w-1,x+r+1)]-a[y*w+Math.Max(0,x-r)];}}
   for(int x=0;x<w;x++){double s=0;for(int i=-r;i<=r;i++)s+=b[Math.Max(0,Math.Min(h-1,i))*w+x];for(int y=0;y<h;y++){a[y*w+x]=(float)(s/(2*r+1));s+=b[Math.Min(h-1,y+r+1)*w+x]-b[Math.Max(0,y-r)*w+x];}}
  }return a;}
 static void SaveGray(float[] a,int w,int h,string f){
  var rnd=new Random(7);using(var bmp=new Bitmap(w,h,PixelFormat.Format24bppRgb)){var d=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bmp.PixelFormat);var buf=new byte[d.Stride*h];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){double v=a[y*w+x]*255+rnd.NextDouble()+rnd.NextDouble()-1;byte c=(byte)Math.Max(0,Math.Min(255,Math.Round(v)));int o=y*d.Stride+x*3;buf[o]=buf[o+1]=buf[o+2]=c;}
  Marshal.Copy(buf,0,d.Scan0,buf.Length);bmp.UnlockBits(d);
  var q=new EncoderParameters(1);q.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,93L);foreach(var c in ImageCodecInfo.GetImageEncoders())if(c.MimeType=="image/jpeg")bmp.Save(f,c,q);}}
 static void Backdrop(string dir){
  int w=1440,h=1000;var a=new float[w*h];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   double u=x/(double)h,v=y/(double)h;
   double wx=u+.22*Math.Sin(v*3.1+.6)+.10*Math.Sin(u*4.3+v*2.2+1.3), wy=v+.20*Math.Sin(u*2.6+.4)+.08*Math.Sin(v*5.1-u*3.0);
   double f=wx*1.05+wy*1.55; double s=.5+.5*Math.Sin(f*6.2);              // silk folds
   double ridge=Math.Pow(s,5)*.95+Math.Pow(.5+.5*Math.Sin(f*6.2+1.15),14)*.35;
   double g1=Math.Exp(-(Math.Pow(u-1.18,2)+Math.Pow(v-.16,2))/.20), g2=Math.Exp(-(Math.Pow(u-.12,2)+Math.Pow(v-.92,2))/.22), g3=Math.Exp(-(Math.Pow(u-.72,2)+Math.Pow(v-.62,2))/.10);
   a[y*w+x]=(float)(.018+ridge*(.70*g1+.52*g2+.20*g3+.045));}
  // 2 and 3 are the waves, 3 softer for looking through glass
  int[] r={13,30};for(int k=0;k<2;k++){var d=Blur((float[])a.Clone(),w,h,r[k],3);Both(d,w,h,dir,k+2,.95f,.62f);}
  // 0 is one quiet tone, 1 adds a soft light from the top right and a weaker one from the bottom left
  for(int k=0;k<2;k++){for(int y=0;y<h;y++)for(int x=0;x<w;x++){double u=x/(double)h,v=y/(double)h,g1=Math.Exp(-(Math.Pow(u-1.25,2)+Math.Pow(v+.05,2))/.55),g2=Math.Exp(-(Math.Pow(u-.05,2)+Math.Pow(v-1.05,2))/.40);a[y*w+x]=(float)(k==0?.052:.040+.145*g1+.075*g2);}Both(a,w,h,dir,k,.965f,.62f);}}
 static void Both(float[] d,int w,int h,string dir,int n,float top,float k){SaveGray(d,w,h,Path.Combine(dir,"dark"+n+".jpg"));var l=new float[d.Length];for(int i=0;i<d.Length;i++)l[i]=top-k*d[i];SaveGray(l,w,h,Path.Combine(dir,"light"+n+".jpg"));}
 static GraphicsPath RR(RectangleF r,float d){var p=new GraphicsPath();p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
 // Logo: an H with a slanted bar on a black glass squircle. Same shape as src/Logo.cs.
 public static Bitmap Logo(int s){
  int k=s<64?8:4,S=s*k;using(var big=new Bitmap(S,S,PixelFormat.Format32bppPArgb)){using(var g=Graphics.FromImage(big)){g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.ScaleTransform(S/100f,S/100f);
   using(var p=RR(new RectangleF(3,3,94,94),46)){
    using(var br=new LinearGradientBrush(new PointF(0,0),new PointF(0,100),Color.FromArgb(58,58,60),Color.FromArgb(5,5,6)))g.FillPath(br,p);
    g.SetClip(p);using(var gp=new GraphicsPath()){gp.AddEllipse(-20,-55,140,100);using(var pg=new PathGradientBrush(gp)){pg.CenterColor=Color.FromArgb(70,255,255,255);pg.SurroundColors=new[]{Color.FromArgb(0,255,255,255)};g.FillPath(pg,gp);}}g.ResetClip();
    using(var br=new LinearGradientBrush(new PointF(0,0),new PointF(100,100),Color.FromArgb(190,255,255,255),Color.FromArgb(30,255,255,255)))using(var pen=new Pen(br,s<40?2.4f:1.5f))g.DrawPath(pen,p);}
   float z=s<40?.92f:.8f;var mark=g.Save();g.TranslateTransform(50,50);g.ScaleTransform(z,z);g.TranslateTransform(-33,-31);
   foreach(var q in new[]{Points(0,0,10.5f,0,10.5f,62,0,62),Points(55.5f,0,66,0,66,62,55.5f,62),Points(10,21,56,32,56,42.5f,10,31.5f)})g.FillPolygon(Brushes.White,q);g.Restore(mark);}
  var o=new Bitmap(s,s,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(o)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(big,new Rectangle(0,0,s,s));}return o;}}
 static PointF[] Points(params float[] v){var p=new PointF[v.Length/2];for(int i=0;i<p.Length;i++)p[i]=new PointF(v[2*i],v[2*i+1]);return p;}
 static void Icon(string f){var sizes=new[]{16,20,24,32,40,48,64,128,256};var data=new List<byte[]>();foreach(var s in sizes)using(var b=Logo(s))using(var m=new MemoryStream()){b.Save(m,ImageFormat.Png);data.Add(m.ToArray());}
  using(var w=new BinaryWriter(File.Create(f))){w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);int o=6+16*sizes.Length;for(int i=0;i<sizes.Length;i++){w.Write((byte)(sizes[i]%256));w.Write((byte)(sizes[i]%256));w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(data[i].Length);w.Write(o);o+=data[i].Length;}foreach(var d in data)w.Write(d);}}
 static void Main(string[] a){string dst=a[0];Backdrop(dst);
  using(var l=Logo(512))l.Save(Path.Combine(dst,"logo.png"),ImageFormat.Png);Icon(Path.Combine(dst,"Hayen.ico"));}
}
