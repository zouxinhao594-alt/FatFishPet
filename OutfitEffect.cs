using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

partial class Pet {
    readonly List<OutfitEffect> outfitEffects=new List<OutfitEffect>(2);

    void ClearOutfitEffects(){
        while(outfitEffects.Count>0)outfitEffects[outfitEffects.Count-1].Stop();
    }
    void SetInteractionEffects(bool enabled){
        prefs.effects=enabled;
        if(!enabled){fx.Children.Clear();ClearOutfitEffects();StopOutfitMotion();if(IsVisible)Animate();}
        Save();
    }
    void AnimateOutfit(Outfit outfit){
        ClearOutfitEffects();
        if(!prefs.effects)return;
        ShowOutfitEffect(pet,outfit);
        if(wardrobe!=null)ShowOutfitEffect(wardrobe.PortraitFor(outfit.Id),outfit);
    }
    void ShowOutfitEffect(Image target,Outfit outfit){
        if(!target.IsVisible)return;
        var layer=AdornerLayer.GetAdornerLayer(target);
        if(layer==null)return;
        var effect=new OutfitEffect(target,layer,LookFor(outfit.Id),outfitEffects);
        outfitEffects.Add(effect);
        effect.Start();
    }

    sealed class OutfitMotif {
        public readonly Geometry Shape;
        public readonly SolidColorBrush Color,Light;
        public readonly bool Falls;
        public OutfitMotif(string path,string color,string light,bool falls=false){
            Shape=Geometry.Parse(path);Shape.Freeze();
            Color=Brush(color);Color.Freeze();
            Light=Brush(light);Light.Freeze();
            Falls=falls;
        }
    }
    const string starPath="M 0,-1 L .25,-.27 1,0 .25,.27 0,1 -.25,.27 -1,0 -.25,-.27 Z";
    const string bubblePath="F0 M 0,-1 A 1,1 0 1 1 0,1 A 1,1 0 1 1 0,-1 Z M 0,-.63 A .63,.63 0 1 1 0,.63 A .63,.63 0 1 1 0,-.63 Z";
    const string leafPath="M -.8,.9 Q -1,-.8 .9,-1 Q 1,.65 -.8,.9 Z";
    static readonly Dictionary<string,OutfitMotif> outfitMotifs=new Dictionary<string,OutfitMotif>{
        {"classic",new OutfitMotif(bubblePath,"#489DDE","#99EBFF")},
        {"claude",new OutfitMotif(starPath,"#D37242","#FFCE80")},
        {"blossom",new OutfitMotif("M 0,.98 C -.4,.5 -1,-.15 -.7,-.73 Q -.38,-1.1 0,-.55 Q .45,-1.1 .74,-.73 C 1,-.15 .43,.56 0,.98 Z","#DF7097","#FFCDDF",true)},
        {"rain",new OutfitMotif("M 0,-1 C -.23,-.47 -.78,.07 -.71,.44 C -.6,1.08 .6,1.08 .71,.44 C .78,.04 .24,-.48 0,-1 Z","#38A9C5","#9CEDF3")},
        {"astral",new OutfitMotif("M .78,-.8 A 1,1 0 1 0 .84,.72 A .83,.83 0 0 1 .78,-.8 Z","#9975E1","#FFE495")},
        {"berry",new OutfitMotif("M 0,-.48 C -.75,-1.15 -1.15,-.15 -.76,.36 L 0,1 .75,.36 C 1.12,-.24 .66,-1.12 0,-.48 Z","#E85071","#FFB6CA")},
        {"captain",new OutfitMotif("M 0,-1 .22,-.23 1,0 .23,.22 0,1 -.22,.22 -1,0 -.23,-.23 Z","#D59439","#FFE7A2")},
        {"garden",new OutfitMotif(leafPath,"#69A24D","#F6CC58",true)},
        {"snow",new OutfitMotif("M -.10,-1 L .10,-1 .10,-.18 .82,-.62 .93,-.44 .20,0 .93,.44 .82,.62 .10,.18 .10,1 -.10,1 -.10,.18 -.82,.62 -.93,.44 -.20,0 -.93,-.44 -.82,-.62 -.10,-.18 Z","#66A5D8","#CEDFFF",true)},
        {"beat",new OutfitMotif("M -.1,-.62 L .95,-.91 .95,-.46 .16,-.25 .16,.49 C .18,1 -.92,1.16 -.94,.6 C -.96,.23 -.45,.05 -.1,.22 Z","#CB43C4","#69E3F1")}
    };
    static OutfitMotif LookFor(string id){return outfitMotifs[id];}

    sealed class OutfitEffect : Adorner {
        static readonly Geometry cloud=FrozenPath(
            "M -.35,.14 C -.49,.12 -.48,-.07 -.39,-.12 " +
            "C -.46,-.23 -.35,-.34 -.25,-.31 C -.23,-.45 -.06,-.49 .035,-.39 " +
            "C .13,-.48 .29,-.43 .31,-.30 C .43,-.32 .49,-.17 .415,-.08 " +
            "C .51,.015 .47,.15 .37,.18 C .41,.31 .26,.395 .17,.35 " +
            "C .11,.48 -.065,.46 -.12,.39 C -.24,.45 -.365,.36 -.35,.28 " +
            "C -.43,.27 -.445,.185 -.35,.14 Z");
        static readonly Geometry curls=FrozenPath(
            "M -.382,-.12 Q -.32,-.163 -.279,-.115 M .31,-.30 Q .30,-.245 .25,-.22 " +
            "M .37,.18 Q .31,.142 .263,.174 M -.12,.39 Q -.155,.334 -.141,.287");
        static readonly LinearGradientBrush vapor=CloudColor();
        static readonly Pen cloudEdge=CloudLine("#C3B5C5",.008),curlLine=CloudLine("#CFBFCD",.007);
        double elapsed;
        readonly AdornerLayer layer;
        readonly OutfitMotif motif;
        readonly List<OutfitEffect> active;
        readonly Pen ring;
        bool stopped;

        public OutfitEffect(Image image,AdornerLayer host,OutfitMotif look,List<OutfitEffect> effects):base(image){
            layer=host;motif=look;active=effects;
            ring=new Pen(look.Color,1.7);ring.Freeze();
            IsHitTestVisible=false;Focusable=false;ClipToBounds=true;
        }
        public void Start(){
            layer.Add(this);
            AdornedElement.IsVisibleChanged+=VisibilityChanged;
        }
        public void SetTime(double seconds){elapsed=seconds;InvalidateVisual();}
        static Geometry FrozenPath(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
        static Pen CloudLine(string color,double width){
            var p=new Pen(Brush(color),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            p.Freeze();return p;
        }
        static LinearGradientBrush CloudColor(){
            var brush=new LinearGradientBrush(Colors.FloralWhite,(Color)ColorConverter.ConvertFromString("#E0D8E8"),72);
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FFF5E9"),.48));
            brush.Freeze();
            return brush;
        }
        void DrawSmoke(DrawingContext dc,double cx,double cy,double size){
            double grow=Ramp(.45,.93,elapsed),release=Ramp(1.12,1.69,elapsed);
            if(grow==0 || release==1)return;
            cy+=size*(.22*(1-grow)-.11*release);
            double radius=size*(.07+.93*grow);
            dc.PushOpacity(grow*(1-release));
            dc.PushTransform(new TranslateTransform(cx,cy));
            dc.PushTransform(new ScaleTransform(radius*(.94+.10*release),radius*(1.02-.09*release)));
            dc.DrawGeometry(vapor,cloudEdge,cloud);
            dc.DrawGeometry(null,curlLine,curls);
            dc.DrawEllipse(vapor,curlLine,new Point(-.35-.06*release,-.32-.06*release),.034,.024);
            dc.DrawEllipse(vapor,curlLine,new Point(.38+.05*release,.30-.03*release),.027,.021);
            dc.Pop();dc.Pop();dc.Pop();
        }
        void VisibilityChanged(object sender,DependencyPropertyChangedEventArgs e){if(!(bool)e.NewValue)Stop();}
        public void Stop(){
            if(stopped)return;
            stopped=true;
            AdornedElement.IsVisibleChanged-=VisibilityChanged;
            layer.Remove(this);
            active.Remove(this);
        }
        protected override void OnRender(DrawingContext dc){
            double size=Math.Min(RenderSize.Width,RenderSize.Height);
            if(size<=0)return;
            double cx=RenderSize.Width*.5,cy=RenderSize.Height*.5;
            DrawSmoke(dc,cx,cy,size);
            double t=(elapsed-1.18)/.90;
            if(t<=0 || t>=1)return;

            // A narrow ellipse traces the hem. Particles fan out beside the face.
            dc.PushOpacity(.76*(1-t));
            dc.DrawEllipse(null,ring,new Point(cx,cy+size*(.29-.12*t)),size*(.19+.25*t),size*(.045+.035*t));
            dc.Pop();
            for(int i=0;i<8;i++){
                double phase=Math.Max(0,(t-(i%3)*.055)/(1-(i%3)*.055));
                if(phase<=0)continue;
                double arc=i*Math.PI/4+.22;
                double side=i%2==0?-1:1;
                double x=cx+side*size*(.18+.19*phase+.075*Math.Sin(arc+phase*2));
                double y=cy+size*(.08+.22*Math.Cos(arc)+(motif.Falls?.13:-.36)*phase-.13*Math.Sin(phase*Math.PI));
                double radius=size*(i%3==0?.040:.028)*(1-.28*phase);
                dc.PushOpacity(Math.Min(1,phase*12)*(1-phase*phase));
                dc.PushTransform(new TranslateTransform(x,y));
                dc.PushTransform(new RotateTransform(side*(15+i*6+48*phase)));
                dc.PushTransform(new ScaleTransform(radius,radius));
                dc.DrawGeometry(i%3==0?motif.Light:motif.Color,null,motif.Shape);
                dc.Pop();dc.Pop();dc.Pop();dc.Pop();
            }
        }
    }
}
