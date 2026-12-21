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
        var race=new Race(road,mode);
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
        foreach(var n in new[]{"Coastline","Coachwork","Contact"}){
            var shader=Resources.Load<Shader>(n);
            Assert.NotNull(shader,n);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader),n);
        }
        foreach(var n in new[]{"Tarmac","Grass","Rock","Sunset","Coat"}){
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
}
