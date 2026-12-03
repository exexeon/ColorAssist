using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
class L{
 static GraphicsPath RR(float x,float y,float w,float h,float r){var p=new GraphicsPath();float d=r*2;p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;}
 static void Main(string[] a){ int S=1024; var b=new Bitmap(S,S,PixelFormat.Format32bppArgb); var g=Graphics.FromImage(b);
  g.SmoothingMode=SmoothingMode.AntiAlias; g.PixelOffsetMode=PixelOffsetMode.HighQuality; g.Clear(Color.Transparent);
  float m=40, R=S-2*m; var bg=RR(m,m,R,R,220);
  using(var br=new LinearGradientBrush(new RectangleF(0,0,S,S),Color.FromArgb(52,40,110),Color.FromArgb(12,14,36),60f)) g.FillPath(br,bg);
  // radial glow behind eye
  g.SetClip(bg);
  var gp=new GraphicsPath(); gp.AddEllipse(S/2f-460,S/2f-460,920,920);
  using(var pg=new PathGradientBrush(gp){CenterColor=Color.FromArgb(150,170,90,255),SurroundColors=new[]{Color.FromArgb(0,40,30,90)}}) g.FillPath(pg,gp);
  // top sheen
  using(var sh=new LinearGradientBrush(new RectangleF(0,m,S,S/2f),Color.FromArgb(40,255,255,255),Color.FromArgb(0,255,255,255),90f)) g.FillPath(sh,RR(m,m,R,R*0.5f,220));
  g.ResetClip();
  float cx=S/2f, cy=S/2f;
  // eye shape (almond) from two arcs
  var eye=new GraphicsPath(); float ew=760, eh=430;
  eye.AddBezier(cx-ew/2,cy, cx-ew/4,cy-eh*0.75f, cx+ew/4,cy-eh*0.75f, cx+ew/2,cy);
  eye.AddBezier(cx+ew/2,cy, cx+ew/4,cy+eh*0.75f, cx-ew/4,cy+eh*0.75f, cx-ew/2,cy); eye.CloseFigure();
  using(var wb=new LinearGradientBrush(RectangleF.Inflate(eye.GetBounds(),2,2),Color.FromArgb(255,255,255),Color.FromArgb(214,220,240),90f)) g.FillPath(wb,eye);
  g.SetClip(eye);
  // iris split: pink left -> blue right, conic-ish via two halves
  float ir=200; var iris=new RectangleF(cx-ir,cy-ir,2*ir,2*ir);
  using(var pk=new LinearGradientBrush(iris,Color.FromArgb(255,130,200),Color.FromArgb(225,25,125),90f)) g.FillPie(pk,iris.X,iris.Y,iris.Width,iris.Height,90,180);
  using(var bl=new LinearGradientBrush(iris,Color.FromArgb(90,215,255),Color.FromArgb(50,95,245),90f)) g.FillPie(bl,iris.X,iris.Y,iris.Width,iris.Height,270,180);
  // iris rays
  using(var rp=new Pen(Color.FromArgb(60,255,255,255),6f)) for(int i=0;i<36;i++){double t=i*Math.PI/18; g.DrawLine(rp,cx+(float)Math.Cos(t)*110,cy+(float)Math.Sin(t)*110,cx+(float)Math.Cos(t)*190,cy+(float)Math.Sin(t)*190);}
  using(var ring=new Pen(Color.FromArgb(120,20,20,60),10f)) g.DrawEllipse(ring,iris);
  // pupil
  using(var pb=new SolidBrush(Color.FromArgb(18,16,40))) g.FillEllipse(pb,cx-95,cy-95,190,190);
  using(var hl=new SolidBrush(Color.FromArgb(235,255,255,255))) g.FillEllipse(hl,cx-75,cy-75,58,58);
  // swap arrow around pupil
  using(var ap=new Pen(Color.White,22f){StartCap=LineCap.Round}){ ap.CustomEndCap=new AdjustableArrowCap(3.2f,3.2f,true); g.DrawArc(ap,cx-140,cy-140,280,280,200,130);}
  // catchlight
  using(var hl2=new SolidBrush(Color.FromArgb(150,255,255,255))) g.FillEllipse(hl2,cx-150,cy+70,34,34);
  g.ResetClip();
  using(var op=new Pen(Color.White,26f){LineJoin=LineJoin.Round}) g.DrawPath(op,eye);
  // sparkle
  Action<float,float,float> star=(x,y,r)=>{var sp=new GraphicsPath(); sp.AddPolygon(new[]{new PointF(x,y-r),new PointF(x+r*0.22f,y-r*0.22f),new PointF(x+r,y),new PointF(x+r*0.22f,y+r*0.22f),new PointF(x,y+r),new PointF(x-r*0.22f,y+r*0.22f),new PointF(x-r,y),new PointF(x-r*0.22f,y-r*0.22f)}); using(var sb=new SolidBrush(Color.FromArgb(240,255,255,255))) g.FillPath(sb,sp);};
  star(800,215,62); star(865,320,28); star(215,800,34);
  b.Save(a[0],ImageFormat.Png);
  int[] sizes={16,20,24,32,40,48,64,128,256}; var frames=new System.Collections.Generic.List<byte[]>();
  foreach(int z in sizes){ var sb=new Bitmap(z,z,PixelFormat.Format32bppArgb); using(var q=Graphics.FromImage(sb)){q.InterpolationMode=InterpolationMode.HighQualityBicubic;q.PixelOffsetMode=PixelOffsetMode.HighQuality;q.DrawImage(b,0,0,z,z);}
   var ms=new System.IO.MemoryStream();
   if(z>=256) sb.Save(ms,ImageFormat.Png); else { var w=new System.IO.BinaryWriter(ms); int mstr=((z+31)/32)*4;
     w.Write(40u);w.Write(z);w.Write(z*2);w.Write((ushort)1);w.Write((ushort)32);w.Write(0u);w.Write((uint)(z*z*4+mstr*z));w.Write(0);w.Write(0);w.Write(0u);w.Write(0u);
     for(int y=z-1;y>=0;y--)for(int x=0;x<z;x++){var c=sb.GetPixel(x,y);w.Write(c.B);w.Write(c.G);w.Write(c.R);w.Write(c.A);} w.Write(new byte[mstr*z]); w.Flush(); }
   frames.Add(ms.ToArray()); }
  using(var f=new System.IO.BinaryWriter(System.IO.File.Create(a[1]))){ f.Write((ushort)0);f.Write((ushort)1);f.Write((ushort)sizes.Length); int off=6+16*sizes.Length;
   for(int i=0;i<sizes.Length;i++){ byte d=(byte)(sizes[i]>=256?0:sizes[i]); f.Write(d);f.Write(d);f.Write((byte)0);f.Write((byte)0);f.Write((ushort)1);f.Write((ushort)32);f.Write((uint)frames[i].Length);f.Write((uint)off); off+=frames[i].Length;}
   foreach(var fr in frames) f.Write(fr); }
 }}
