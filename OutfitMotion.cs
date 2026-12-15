using System;
using System.Windows.Media.Imaging;

partial class Pet {
    // Four authored garment-handling frames supplement the sixteen interaction poses.
    const int UndoFastening=16, SlipArmOut=17, ThreadSleeve=18, SmoothHem=19;
    const int FirstTransitionPose=20, BetweenFrames=6, PoseCount=FirstTransitionPose+4*BetweenFrames;
    const double ClothesSwapTime=1.0, DressingDuration=2.24;
    struct DressStep {
        public int Pose;
        public double X,Y,Lean,Stretch;
    }
    Outfit visibleOutfit,changingOutfit;
    double changeStarted,changeAge;

    static double Ramp(double start,double end,double time){
        double t=Math.Max(0,Math.Min(1,(time-start)/(end-start)));
        return t*t*(3-2*t);
    }

    void DisplayOutfit(Outfit outfit){
        if(visibleOutfit==outfit)return;
        if(visibleOutfit!=null)visibleOutfit.ReleaseDressing();
        Array.Copy(outfit.Frames,sprites,16);
        visibleOutfit=outfit;
        ResetRig();
    }
    BitmapSource FrameArt(int pose){
        if(pose<16)return sprites[pose];
        if(pose<FirstTransitionPose)return visibleOutfit.DressingFrames[pose-UndoFastening];
        return visibleOutfit.TransitionFrames[pose-FirstTransitionPose];
    }
    static int Between(int row,int from,int to,double start,double end,double age){
        int step=(int)Math.Floor(Ramp(start,end,age)*(BetweenFrames+1)+.5);
        if(step==0)return from;
        if(step>BetweenFrames)return to;
        return FirstTransitionPose+row*BetweenFrames+step-1;
    }
    void EndDressing(bool finish){
        if(changingOutfit==null)return;
        if(finish)DisplayOutfit(changingOutfit);
        if(changingOutfit!=visibleOutfit)changingOutfit.ReleaseDressing();
        for(int id=UndoFastening;id<PoseCount;id++)rigCache.Remove(id);
        pet.Opacity=1;
        if(wardrobe!=null)wardrobe.RestorePreview(changingOutfit.Id);
        ClearOutfitEffects();
        changingOutfit=null;
    }
    void StopOutfitMotion(){EndDressing(true);}

    void StartDressing(Outfit outfit){
        InterruptIdle();
        // Load both halves before the first visible frame, so file decoding cannot stall the reveal.
        visibleOutfit.LoadDressing();
        outfit.LoadDressing();
        changingOutfit=outfit;
        changeAge=0;
        changeStarted=Now;
        AnimateOutfit(outfit);
    }
    bool RedirectDressing(Outfit outfit){
        if(changingOutfit==null)return false;
        double age=Math.Max(changeAge,Now-changeStarted);
        if(age>1.12 || (outfit==visibleOutfit && age<.78))return false;
        outfit.LoadDressing();
        if(wardrobe!=null)wardrobe.RestorePreview(changingOutfit.Id);
        if(changingOutfit!=visibleOutfit)changingOutfit.ReleaseDressing();
        changingOutfit=outfit;
        AnimateOutfit(outfit);
        return true;
    }

    bool SampleOutfitMotion(double now,out DressStep sample){
        sample=new DressStep();
        if(changingOutfit==null)return false;
        double age=changeAge=Math.Max(changeAge,now-changeStarted);
        if(age>=DressingDuration){StopOutfitMotion();return false;}

        // One clock controls both images, both clouds and the instant the visible garment changes.
        double opacity=1-Ramp(.78,.91,age)*(1-Ramp(1.12,1.34,age));
        foreach(var effect in outfitEffects)effect.SetTime(age);
        pet.Opacity=opacity;
        if(age>=ClothesSwapTime)DisplayOutfit(changingOutfit);
        double weight=visibleOutfit.GarmentWeight;
        double loosenEnd=.66+.07*weight, smoothStart=1.44+.05*weight, smoothEnd=1.83+.06*weight;
        if(age<.24)sample.Pose=Between(0,4,UndoFastening,0,.19,age);
        else if(age<ClothesSwapTime)sample.Pose=Between(1,UndoFastening,SlipArmOut,.24,loosenEnd,age);
        else if(age<1.96)sample.Pose=Between(2,ThreadSleeve,SmoothHem,smoothStart,smoothEnd,age);
        else sample.Pose=Between(3,SmoothHem,4,1.96,2.22,age);

        double reach=Ramp(0,.19,age)*(1-Ramp(.28,.56,age));
        double turn=Ramp(.24,loosenEnd,age)*(1-Ramp(1.10,1.43,age));
        double pull=Ramp(1.09,1.38,age)*(1-Ramp(smoothStart,smoothEnd,age));
        double pat=Ramp(smoothStart,smoothEnd,age)*(1-Ramp(1.94,2.17,age));
        double settle=Math.Sin(Math.PI*Ramp(1.95,2.20,age));
        sample.Lean=2.5*reach-5.8*turn+(4.0+weight)*pull+1.8*pat-.9*settle;
        sample.X=-.024*turn+.018*pull;
        sample.Y=.012*reach-.014*pull+.016*pat-.005*settle;
        sample.Stretch=-.016*reach+.019*pull-.016*pat;
        if(wardrobe!=null)wardrobe.ShowBodyPose(changingOutfit.Id,sample,FrameArt(sample.Pose),opacity);
        return !sleep && !drag && !gliding && !playing && !busy && !editor.IsVisible;
    }
}
