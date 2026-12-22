using System.Collections;
using Coast;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static UnityEngine.Mathf;

public sealed class WheelTrialChecks
{
    [Test] public void ProjectionKeepsProgressAcrossTheStartingLine()
    {
        var route=new Route();
        var position=Scenery.At(route,route.length+1.2f,-1.4f);
        var distance=WheelTrial.Project(route,route.length-.25,position,out var lane);
        Assert.That(distance-route.length,Is.EqualTo(1.2).Within(.045));
        Assert.That(lane,Is.EqualTo(-1.4).Within(.045));
    }
    [Test] public void HighSpeedLockIsSmallerButNotZero()
    {
        Assert.Greater(WheelTrial.SteeringLimit(2),WheelTrial.SteeringLimit(25));
        Assert.That(WheelTrial.SteeringLimit(52),Is.InRange(6f,10f));
    }
}

// Keep the checks in the cloud build’s Editor test suite, but enter Play Mode
// for each real local-physics scene. The teardown also runs on assertion failure.
public sealed class WheelTrialRuntimeChecks
{
    [UnitySetUp] public IEnumerator EnterSimulation()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown] public IEnumerator ExitSimulation()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    [Test] public void WheelCollidersDriveAndBrakeOnTheCoastalTrack()
    {
        var route=new Route();
        using var trial=new WheelTrial(route);
        Assert.GreaterOrEqual(trial.GroundedCount,3);
        var car=new Driver();
        for(int i=0;i<145;i++)trial.Step(car,0,1,0,false,true,1);
        Assert.Greater(car.distance,6);
        Assert.Greater(car.speed,8);
        Assert.Less(System.Math.Abs(car.lane),1.0);
        for(int i=0;i<150;i++)trial.Step(car,0,0,1,false,true,1);
        Assert.Less(car.speed,3);
    }
    [Test] public void SameBendPermitsCountersteerAtRacingSpeed()
    {
        var route=new Route();
        // Take an actual curved section, not a straight demo floor.
        double corner=35;
        for(int m=35;m<1450;m+=5) if(Abs((float)route.Curve(m))>.005f){corner=m;break;}
        Assert.Greater(Abs((float)route.Curve(corner)),.005f);
        using var trial=new WheelTrial(route);
        trial.Reset(corner,0,31);
        var w=new Driver();
        var baseline=new Race(route,Coast.Event.TimeTrial){brakeHelp=false,assist=false,progressiveButtons=true};
        baseline.Player.distance=corner; baseline.Player.speed=31;
        for(int i=0;i<18;i++){
            trial.Step(w,.45f,0,0,false,false,1);
            baseline.Step(WheelTrial.Dt,.45,0,0,false);
        }
        float first=trial.Rack;
        Assert.Greater(first,2);
        for(int i=0;i<16;i++)trial.Step(w,-.45f,0,0,false,false,1);
        Assert.Less(trial.Rack,-2);
        Assert.Greater(w.speed,18);
        Assert.That(w.lane,Is.InRange(-8.9,8.9));
        Assert.Greater(baseline.Player.distance,corner);
        Assert.Greater(w.distance,corner);
    }
    [Test] public void RailGrazeKeepsTheCarMovingAlongTheRoad()
    {
        var route=new Route();
        using var trial=new WheelTrial(route);
        trial.Reset(40,8.05f,29,9);
        var w=new Driver();
        double furthest=0;
        for(int i=0;i<30;i++){trial.Step(w,0,0,0,false,false,1);furthest=System.Math.Max(furthest,w.lane);}
        Assert.That(furthest,Is.InRange(8.02,9.2));
        Assert.Greater(w.distance,46);
        Assert.Greater(w.speed,12);
    }
}
