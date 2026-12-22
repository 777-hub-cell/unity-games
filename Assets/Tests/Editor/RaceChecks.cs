using Coast;
using NUnit.Framework;
using UnityEngine;
using RaceType=Coast.Event;
public class RaceChecks
{
    [TestCase(RaceType.Circuit)]
    [TestCase(RaceType.TimeTrial)]
    [TestCase(RaceType.Sprint)]
    public void AssistedRunFinishes(RaceType mode)
    {
        var road=new Route();
        Assert.Less((road.At(0)-road.At(road.length)).Length,.001);
        var race=new Race(road,mode){assist=true};
        for(int j=0;j<60*180&&race.Player.finish==0;j++){
            var p=race.Player;
            var safe=road.Limit(p.distance+5,10.7);
            race.Step(1d/60,0,p.speed<safe?1:0,p.speed>safe+.8?1:0,false);
            if(System.Math.Abs(p.lane)>8.21)Assert.Fail("Crossed guardrail");
        }
        Assert.Greater(race.Player.finish,0);
        Assert.That(race.place,Is.InRange(1,race.cars.Length));
        double frozen=race.time;
        race.Step(1d/60,1,1,0,false);
        Assert.AreEqual(frozen,race.time);
    }
    [Test] public void CarAndSceneAssetsLoad()
    {
        foreach(var name in new[]{"Italia","Rival"}){
            var kit=new CarKit(name);
            Assert.AreEqual(6,kit.parts.Length);
            Assert.Greater(kit.parts[0].bounds.size.z,4);
            Assert.Greater(kit.pivots[4].z-kit.pivots[1].z,2.6f);
            foreach(var part in kit.parts)Object.DestroyImmediate(part);
        }
        foreach(var n in new[]{"Coastline","Coachwork","Contact","Canopy","Guide"}){
            var shader=Resources.Load<Shader>(n);
            Assert.NotNull(shader,n);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader),n);
        }
        foreach(var n in new[]{"Tarmac","Grass","Rock","Sunset","Coat","Tiles","Stucco","Canopy"}){
            var texture=RaceTextures.Get(n);
            Assert.NotNull(texture,n);
            Assert.GreaterOrEqual(texture.width,512,n);
            Assert.Greater(texture.mipmapCount,1,n);
            Assert.IsFalse(texture.isReadable,n);
        }
        Assert.NotNull(Resources.Load<Font>("Barlow"));
    }
    [Test] public void BrakesStopAndSteeringChangesLane()
    {
        var race=new Race(new Route(),RaceType.TimeTrial);
        for(int j=0;j<100;j++)race.Step(1d/60,.28,1,0,false);
        Assert.Greater(race.Player.lane,0);
        for(int j=0;j<160;j++)race.Step(1d/60,0,0,1,false);
        Assert.AreEqual(0,race.Player.speed);
    }
    [TestCase(-1)]
    [TestCase(1)]
    public void ChangeLaneAtNinetyKmh(int sign)
    {
        var race=new Race(new Route(),RaceType.TimeTrial){assist=true};
        race.Player.speed=25;
        for(int i=0;i<60;i++)race.Step(1d/60,i<24?sign:0,0,0,false);
        Assert.Greater(sign*race.Player.lane,2.5);
        Assert.Less(sign*race.Player.lane,4.6);
    }
    [Test] public void StickDeadZoneAndTravel()
    {
        Assert.AreEqual(0,Race.Axis(.03,.07,1));
        Assert.AreEqual(-1,Race.Axis(-1,.07,1));
        Assert.AreEqual(1,Race.Axis(1,.07,1));
        Assert.Greater(Race.Axis(.75,.07,1),Race.Axis(.4,.07,1));
    }
    [Test] public void RailScrapePreservesForwardMotion()
    {
        var r=new Race(new Route(),RaceType.TimeTrial);
        r.Player.speed=30;r.Player.angle=.12;r.Player.lane=8.19;
        r.Step(1d/60,0,0,0,false);
        Assert.That(r.Player.lane,Is.InRange(8d,8.201));
        Assert.Greater(r.Player.speed,27);
        Assert.Greater(r.Player.distance,0);
        Assert.LessOrEqual(r.Player.angle,0);
    }
    [TestCase(0,false)]
    [TestCase(.65,true)]
    public void ImpactDependsOnContactPoint(double offset,bool spins)
    {
        var r=new Race(new Route(),RaceType.Circuit);
        var a=r.Player;var b=r.cars[1];
        a.lane=offset;b.lane=0;a.distance=56;b.distance=60.5;a.speed=38;b.speed=21;
        double peak=0;
        for(int i=0;i<130;i++){
            double previous=a.distance;r.Step(1d/60,0,1,0,false);
            Assert.GreaterOrEqual(a.distance,previous);
            peak=System.Math.Max(peak,System.Math.Abs(b.rotation));
        }
        if(spins)Assert.Greater(peak,1);
        else Assert.Less(peak,.2);
    }
    [Test] public void FinishingAgainstTheRailStaysInBounds()
    {
        var r=new Race(new Route(),RaceType.TimeTrial);
        r.Player.distance=r.goal-.1;
        r.Player.lane=8.199;r.Player.speed=30;r.Player.angle=.12;
        r.Step(1d/60,0,0,0,false);
        Assert.Greater(r.Player.finish,0);
        Assert.LessOrEqual(r.Player.lane,8.2);
    }
    [Test] public void SustainedBarrierContactCostsSpeed()
    {
        var r=new Race(new Route(),RaceType.TimeTrial){assist=false,brakeHelp=false};
        r.Player.speed=30;r.Player.angle=.12;r.Player.lane=8.19;
        for(int i=0;i<60;i++)r.Step(1d/60,1,1,0,false);
        Assert.That(r.Player.speed,Is.InRange(4d,24d));
        Assert.Greater(r.Player.distance,10);
    }
    [Test] public void BrakeGuideIsSmoothAcrossTheStart()
    {
        var road=new Route();
        for(int i=-20;i<1800;i++){
            Assert.That(road.Pace(i),Is.InRange(12d,72d));
            Assert.LessOrEqual(System.Math.Abs(road.Line(i)),3.56);
            Assert.AreEqual(road.Pace(i),road.Pace(i+road.length),.0001);
            Assert.AreEqual(road.Line(i),road.Line(i+road.length),.0001);
        }
    }
    [Test] public void ThumbReversalAndRelease()
    {
        var r=new Race(new Route(),RaceType.TimeTrial);
        r.Player.speed=25;
        for(int i=0;i<24;i++)r.Step(1d/60,1,0,0,false);
        Assert.Greater(r.Player.lane,.89);
        for(int i=0;i<5;i++)r.Step(1d/60,-1,0,0,false);
        Assert.Less(r.Player.yawRate,0);
        for(int i=0;i<12;i++)r.Step(1d/60,0,0,0,false);
        Assert.Less(System.Math.Abs(r.Player.steer),.01);
    }
    [Test] public void ManualSteeringDoesNotFollowBends()
    {
        var race=new Race(new Route(),RaceType.TimeTrial){brakeHelp=false};
        int bend=0;
        for(int i=1;i<race.track.length;i++)
            if(System.Math.Abs(race.track.Curve(i))>System.Math.Abs(race.track.Curve(bend)))bend=i;
        race.Player.distance=bend;
        race.Player.speed=16;
        Assert.Greater(System.Math.Abs(race.track.Curve(bend)),.006);
        for(int i=0;i<10;i++)race.Step(1d/60,0,0,0,false);
        Assert.AreEqual(0,race.Player.yawRate,.000001);
        Assert.Greater(System.Math.Abs(race.Player.angle),.002);
    }
    [TestCase(-1)]
    [TestCase(1)]
    public void ButtonsNudgeImmediatelyAndHoldAddsLock(int direction)
    {
        var r=new Race(new Route(),RaceType.TimeTrial){progressiveButtons=true,brakeHelp=false};
        r.Player.speed=12;
        r.Step(1d/60,direction,0,0,false);
        Assert.That(direction*r.Player.yawRate,Is.InRange(.01d,.20d));
        for(int i=0;i<14;i++)r.Step(1d/60,direction,0,0,false);
        Assert.Greater(direction*r.Player.steer,.95);
        Assert.Greater(direction*r.Player.yawRate,.75);
        for(int i=0;i<14;i++)r.Step(1d/60,0,0,0,false);
        Assert.Less(System.Math.Abs(r.Player.steer),.01);
    }
    [Test] public void DraftOnlyInWakeAcrossTheLapLine()
    {
        var r=new Race(new Route(),RaceType.Circuit);
        r.Player.distance=r.track.length-7;r.Player.speed=33;r.Player.lane=0;
        r.cars[1].distance=4;r.cars[1].speed=33;r.cars[1].lane=0;
        r.cars[2].distance=100;r.cars[3].distance=120;
        Assert.AreEqual(11,r.Gap(r.Player,r.cars[1]),.01);
        for(int i=0;i<15;i++)r.Step(1d/60,0,1,0,false);
        Assert.Greater(r.Player.draft,.35);
        r.Player.lane=6;
        for(int i=0;i<30;i++)r.Step(1d/60,0,1,0,false);
        Assert.Less(r.Player.draft,.06);
    }
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void RivalsCanCompleteBothLaps(int difficulty)
    {
        var r=new Race(new Route(),RaceType.Circuit){difficulty=difficulty};
        for(int i=0;i<150*60;i++)r.Step(1d/60,0,0,0,false);
        for(int j=1;j<4;j++)Assert.Greater(r.cars[j].finish,0);
    }
}
