using System;
using System.Collections.Generic;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class RocketDesignTests
    {
        private static RocketController Fly(RocketDesign d)
        {
            var system=GravitySystem.CreateSolarSystem();
            var r=new RocketController(system, new RocketEngine(1000,300),100,1, system.Bodies[1].Position + new DoubleVector2(7000000,0), system.Bodies[1].Velocity, 0);
            r.ConfigureStages(d.TopMass,d.BuildStages(1)); r.ConfigureCapsuleSystems(d.HeatShield,d.Parachute); r.ConfigureTopLength(d.TopHeight);
            return r;
        }
        [Test] public void PartsDetermineMassFuelAndThrust()
        {
            var d=RocketDesign.CreateDefault(); var stages=d.BuildStages(1);
            Assert.That(stages.Count, Is.EqualTo(2));
            Assert.That(stages[0].FuelKg, Is.EqualTo(RocketDesign.Tanks[5].Fuel));
            Assert.That(stages[0].DryMassKg, Is.EqualTo(RocketDesign.Tanks[5].Dry+RocketDesign.Engines[3].Dry+350+300));
            Assert.That(stages[0].Engine.MaximumThrustNewtons, Is.EqualTo(RocketDesign.Engines[3].Thrust));
            Assert.That(stages[0].LengthMeters, Is.EqualTo((4+23+1)*1.5).Within(1e-9));
            Assert.That(d.BuildStages(1.25)[0].FuelKg, Is.EqualTo(stages[0].FuelKg*1.25));
            Assert.That(d.TopMass, Is.EqualTo(5000)); Assert.That(d.Warnings(1), Is.Empty);
        }
        [Test] public void SeparationRetainsMassAndDesignedHeight()
        {
            var d=RocketDesign.CreateDefault(); var r=Fly(d);
            var mass=r.MassKg; var length=r.LengthMeters;
            Assert.That(length, Is.EqualTo(d.TotalHeight).Within(1e-8));
            var stage=r.SeparateStage(2,d.Stages[0].Height);
            Assert.That(r.MassKg+stage.Stage.MassKg, Is.EqualTo(mass).Within(1e-8));
            Assert.That(r.LengthMeters, Is.EqualTo(length-d.Stages[0].Height).Within(1e-8));
        }
        [Test] public void NoseConeChangesDragMassAndTopLength()
        {
            var d=RocketDesign.CreateDefault(); var parts=RocketDesignEditor.CopyOf(d.Parts);
            parts.Add(new BuildPart { Kind=PartKind.Nose, Value=2, Row=(int)Math.Round(d.TotalHeight/1.5) });
            var pointed=new RocketDesign(parts);
            Assert.That(pointed.BuildStages(1)[0].DragCoefficient, Is.LessThan(d.BuildStages(1)[0].DragCoefficient));
            Assert.That(pointed.TopMass, Is.GreaterThan(d.TopMass));
            Assert.That(pointed.TopHeight, Is.EqualTo(d.TopHeight+4.5));
        }
        [Test] public void AnyCombinationOfPartsCanBeLaunched()
        {
            var kinds=new List<(PartKind,int)>
            { (PartKind.Tank,1),(PartKind.Engine,2),(PartKind.Capsule,0),(PartKind.Nose,1),(PartKind.HeatShield,0),(PartKind.Parachute,0),(PartKind.Separator,0) };
            foreach(var a in kinds) foreach(var b in kinds) foreach(var c in kinds)
            {
                var d=new RocketDesign(RocketLayout.Stack(a,b,c)); var r=Fly(d);
                d.Warnings(1);
                r.Advance(.2);
                for(int i=0;i<d.Stages.Count;i++) if(d.CanSeparate(i)) Assert.That(r.SeparateStage(2,d.Stages[i].Height), Is.Not.Null);
                r.Advance(.2);
            }
        }
        [Test] public void ParachuteOpensAtItsOwnPlace()
        {
            var d=new RocketDesign(RocketLayout.Stack((PartKind.HeatShield,0),(PartKind.Parachute,0),(PartKind.Capsule,0),(PartKind.Nose,1)));
            Assert.That(d.ParachutePlace.Y, Is.EqualTo(3).Within(1e-9)); Assert.That(d.ParachutePlace.X, Is.EqualTo(0).Within(1e-9)); Assert.That(d.TopHeight, Is.GreaterThan(3));
        }
        [Test] public void EmptyGridAndLooseCapsuleWork()
        {
            Assert.That(new RocketDesign(new List<BuildPart>()).Rocket, Is.Empty);
            var d=new RocketDesign(RocketLayout.Stack((PartKind.Capsule,0)));
            Assert.That(d.Stages, Is.Empty); Assert.That(d.HasCapsuleFrom(0), Is.True);
            var system=GravitySystem.CreateSolarSystem(); var r=RocketController.OnEarthSurface(system,100,1,1000,300);
            r.ConfigureStages(d.TopMass,d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight); r.Advance(1);
            Assert.That(r.State, Is.EqualTo(ContactState.Grounded));
        }
        [Test] public void EngineOnlyHoldsOnToTheTankAboveIt()
        {
            // The engine between two tanks does not hold the lower tank.
            var d=new RocketDesign(RocketLayout.Stack((PartKind.Tank,1),(PartKind.Engine,3),(PartKind.Tank,2),(PartKind.Capsule,0)));
            Assert.That(d.Rocket.Count, Is.EqualTo(3)); Assert.That(d.Stages[0].Engines.Count, Is.EqualTo(1));
            var loose=RocketLayout.Stack((PartKind.Tank,1),(PartKind.Capsule,0)); loose.Add(new BuildPart { Kind=PartKind.Engine, Value=1, Column=3 });
            Assert.That(string.Join("|",new RocketDesign(loose).Warnings(1)), Does.Contain("Losse motor"));
        }
        [Test] public void TurnedRocketStandsUprightAtTheLaunch()
        {
            var d=RocketDesign.CreateDefault(); var parts=RocketDesignEditor.CopyOf(d.Parts);
            for(int i=0;i<3;i++)
            {
                RocketDesignEditor.Turn(parts); var turned=new RocketDesign(parts);
                Assert.That(turned.Rocket.Count, Is.EqualTo(d.Rocket.Count)); Assert.That(turned.TotalHeight, Is.EqualTo(d.TotalHeight).Within(1e-9));
                Assert.That(turned.Stages.Count, Is.EqualTo(2)); Assert.That(turned.Warnings(1), Is.Empty);
            }
        }
        [Test] public void SidewaysEnginePushesSideways()
        {
            // A lying tank under the capsule with one engine below it and one at its right end.
            var parts=RocketLayout.Stack((PartKind.Engine,1),(PartKind.Tank,2),(PartKind.Capsule,0));
            var side=RocketLayout.Stack((PartKind.Engine,1)); RocketLayout.TurnRight(side); RocketLayout.TurnRight(side); RocketLayout.TurnRight(side);
            foreach(var p in side) { p.Column=3; p.Row=4; } parts.AddRange(side);
            var stage=new RocketDesign(parts).BuildStages(1)[0];
            Assert.That(stage.Engine.MaximumThrustNewtons, Is.EqualTo(1800000)); Assert.That(stage.Push.X, Is.EqualTo(-.5).Within(1e-9)); Assert.That(stage.Push.Y, Is.EqualTo(.5).Within(1e-9));
        }
        [Test] public void StageWithoutSeparatorStaysAttached()
        {
            var d=new RocketDesign(RocketLayout.Stack((PartKind.Engine,1),(PartKind.Tank,1),(PartKind.Capsule,0)));
            Assert.That(d.CanSeparate(0), Is.False); Assert.That(d.Top.Has(PartKind.Capsule), Is.True);
            Assert.That(new RocketDesign(RocketLayout.Stack((PartKind.Engine,1),(PartKind.Tank,1),(PartKind.Separator,0))).CanSeparate(0), Is.False);
        }
    }
}
