using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Runtime.App;
using UnityEngine;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U3.1.5: Thrust and Hop belong to the contact that began on them, whatever another finger does.</summary>
    public sealed class RacePadsTests
    {
        private static readonly Vector2 Thrust = new Vector2(500,60), Hop = new Vector2(500,160), Away = new Vector2(100,300);
        private RacePads _pads;

        [SetUp]
        public void Place()
        {
            _pads = new RacePads();
            _pads.Place(Ability.Thrust,new Rect(460,20,80,80));
            _pads.Place(Ability.Hop,new Rect(465,125,70,70));
        }

        private Ability? Send(int id,Phase phase,Vector2 position) => _pads.Receive(id,phase,position,out var ability) ? ability : (Ability?)null;

        [Test]
        public void TwoFingersPressBothPadsAndLiftOnTheirOwn()
        {
            Assert.AreEqual(Ability.Thrust,Send(1,Phase.Began,Thrust));
            Assert.AreEqual(Ability.Hop,Send(2,Phase.Began,Hop));
            Assert.IsTrue(_pads.Held(Ability.Thrust) && _pads.Held(Ability.Hop));
            Assert.IsNull(Send(1,Phase.Ended,Thrust));
            Assert.IsFalse(_pads.Held(Ability.Thrust));
            Assert.IsTrue(_pads.Held(Ability.Hop));
            Assert.AreEqual(Ability.Thrust,Send(3,Phase.Began,Thrust),"the other thumb still holds Hop");
        }

        [Test]
        public void AFingerKeepsItsPadAndCannotSlideOntoOne()
        {
            Assert.IsNull(Send(1,Phase.Began,Away));
            Assert.IsNull(Send(1,Phase.Moved,Thrust));
            Assert.IsFalse(_pads.Held(Ability.Thrust));
            Assert.AreEqual(Ability.Thrust,Send(2,Phase.Began,Thrust));
            Assert.IsNull(Send(2,Phase.Moved,Hop));
            Assert.IsTrue(_pads.Held(Ability.Thrust));
            Assert.IsFalse(_pads.Held(Ability.Hop));
            Assert.IsNull(Send(3,Phase.Began,Thrust),"a held pad takes no second finger");
            Assert.IsNull(Send(3,Phase.Ended,Thrust));
            Assert.IsTrue(_pads.Held(Ability.Thrust));
        }

        [Test]
        public void CancelsAndMovedPadsLetGo()
        {
            Send(1,Phase.Began,Thrust);
            Assert.IsNull(Send(1,Phase.Canceled,Thrust));
            Assert.IsFalse(_pads.Held(Ability.Thrust));
            Send(1,Phase.Began,Thrust);
            Send(2,Phase.Began,Hop);
            _pads.CancelAll();
            Assert.IsFalse(_pads.Held(Ability.Thrust) || _pads.Held(Ability.Hop));
            Send(3,Phase.Began,Thrust);
            _pads.Place(Ability.Thrust,_pads[Ability.Thrust]);
            Assert.IsTrue(_pads.Held(Ability.Thrust),"the same place again changes nothing");
            _pads.Place(Ability.Thrust,new Rect(0,0,80,80));
            Assert.IsFalse(_pads.Held(Ability.Thrust));
        }

        [Test]
        public void AFingerIsKnownWhileItHoldsAPad()
        {
            Send(1,Phase.Began,Thrust);
            Send(2,Phase.Began,Away);
            Assert.IsTrue(_pads.Owns(1));
            Assert.IsFalse(_pads.Owns(2),"beside the pads");
            Send(1,Phase.Ended,Away);
            Assert.IsFalse(_pads.Owns(1));
        }

        [Test]
        public void OnlyTheCircleCountsAndAnUnplacedPadHasNone()
        {
            Assert.IsNull(Send(1,Phase.Began,new Vector2(462,22)));
            Assert.AreEqual(Ability.Thrust,Send(1,Phase.Began,new Vector2(500,21)));
            var empty = new RacePads();
            Assert.IsFalse(empty.Receive(1,Phase.Began,new Vector2(1,1),out _));
        }
    }
}
