using System.Collections;
using NUnit.Framework;
using RoadsterRace.Core.Computer;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>Several people touch one phone (OI-28): every finger keeps the button it landed on, whatever the others do.</summary>
    public sealed class ManyFingersPlayTests : UiPlay
    {
        // The circuit's picture in race setup, where no control is.
        private Vector2 Beside(int finger) => Item("Newport Island, CLUB 2, 351 metres").Frame.center+new Vector2(5*finger,3*finger);

        [UnityTest]
        public IEnumerator APressCountsWhileSevenOtherFingersLandElsewhere()
        {
            yield return Go(GamePhase.Setup);
            var hard = Item("Hard computer rivals");
            Assert.AreNotEqual(Difficulty.Hard,Ui.Settings.Difficulty);
            Touch(1,Phase.Began,hard.Frame.center);
            yield return null;
            for (int i = 2; i <= 8; i++) Touch(i,Phase.Began,Beside(i));
            yield return null;
            Touch(1,Phase.Ended,hard.Frame.center);
            yield return Frames(2);
            Assert.AreEqual(Difficulty.Hard,Ui.Settings.Difficulty);
            for (int i = 2; i <= 8; i++) Touch(i,Phase.Ended,Beside(i));
            yield return Frames(2);
            Assert.AreEqual(("setup",Difficulty.Hard),(Ui.Page.Name,Ui.Settings.Difficulty));
            // The next tap may land on exactly the same pixel.
            yield return Tap(Item("Easy computer rivals").Frame.center);
            yield return Tap(hard.Frame.center);
            Assert.AreEqual(Difficulty.Hard,Ui.Settings.Difficulty);
        }

        [UnityTest]
        public IEnumerator TwoFingersPressTwoButtonsAtOnce()
        {
            yield return Go(GamePhase.Setup);
            Vector2 easy = Item("Easy computer rivals").Frame.center, laps = Item("5 laps").Frame.center;
            Touch(1,Phase.Began,easy);
            Touch(2,Phase.Began,laps);
            yield return null;
            Touch(2,Phase.Ended,laps);
            Touch(1,Phase.Ended,easy);
            yield return Frames(2);
            Assert.AreEqual((Difficulty.Easy,5),(Ui.Settings.Difficulty,Ui.Settings.Race.Laps));
        }

        [UnityTest]
        public IEnumerator OnlyAFingerThatBeginsAndEndsOnAButtonPressesIt()
        {
            yield return Go(GamePhase.Setup);
            var start = Item("Start").Frame.center;
            int laps = Ui.Settings.Race.Laps;
            Touch(1,Phase.Began,start);
            yield return null;
            Touch(1,Phase.Moved,Beside(0));
            yield return null;
            Touch(1,Phase.Ended,Beside(0));
            yield return Frames(2);
            Assert.AreEqual("setup",Ui.Page.Name,"slid off");
            Touch(1,Phase.Began,Beside(0));
            yield return null;
            Touch(1,Phase.Moved,start);
            yield return null;
            Touch(1,Phase.Ended,start);
            yield return Frames(2);
            Assert.AreEqual("setup",Ui.Page.Name,"slid onto it");
            Touch(1,Phase.Began,start);
            yield return null;
            Touch(1,Phase.Canceled,start);
            yield return Frames(2);
            Assert.AreEqual("setup",Ui.Page.Name,"taken away by the phone");
            // A page that opens under a finger gets nothing from it: the settings' buttons stand elsewhere, but Home is on both pages.
            Vector2 gear = Item("Settings").Frame.center, home = Item("Home").Frame.center;
            Touch(1,Phase.Began,home);
            yield return null;
            Touch(2,Phase.Began,gear);
            yield return null;
            Touch(2,Phase.Ended,gear);
            yield return Frames(2);
            Assert.AreEqual("settings",Ui.Page.Name);
            Touch(1,Phase.Ended,Item("Home").Frame.center);
            yield return Frames(2);
            Assert.AreEqual(("settings",laps),(Ui.Page.Name,Ui.Settings.Race.Laps));
        }

        /// <summary>The page is built again when something on it changes. That may not take the button from another person's finger.</summary>
        [UnityTest]
        public IEnumerator AFingerKeepsItsButtonWhileThePageIsBuiltAgain()
        {
            yield return Go(GamePhase.Setup);
            Ui.OpenGarage();
            yield return Frames(3);
            var done = Item("Done").Frame.center;
            Touch(1,Phase.Began,done);
            yield return null;
            yield return Tap(Item("Crimson paint").Frame.center);
            Assert.AreEqual("crimson",Ui.Settings.Race.Drivers[0].Paint);
            Touch(1,Phase.Ended,done);
            yield return Frames(2);
            Assert.AreEqual("setup",Ui.Page.Name);
        }

        [UnityTest]
        public IEnumerator AFingerThatMovesAListPressesNothingInIt()
        {
            // This screen, but with room for only 240 points from top to bottom.
            var real = Ui.Frame();
            var low = new UiFrame(real.Screen,real.Safe,real.Screen.y/240,1);
            Ui.Frame = () => low;
            Ui.OpenSettings();
            yield return Frames(4);
            var row = Item("Sound");
            Assert.IsNotNull(row.List);
            bool sound = Ui.Sound;
            var at = row.Frame.center;
            Touch(1,Phase.Began,at);
            yield return null;
            for (int i = 1; i <= 10; i++)
            {
                Touch(1,Phase.Moved,at+new Vector2(0,6*i*low.Scale));
                yield return null;
            }
            Assert.Greater(row.List.scrollOffset.y,10,"the list follows the finger");
            for (int i = 9; i >= 0; i--)
            {
                Touch(1,Phase.Moved,at+new Vector2(0,6*i*low.Scale));
                yield return null;
            }
            Touch(1,Phase.Ended,at);
            yield return Frames(2);
            Assert.AreEqual(("settings",sound),(Ui.Page.Name,Ui.Sound));
            Item("Touch test").List.ScrollTo(Item("Touch test").Element);
            yield return Frames(3);
            yield return Tap(Item("Touch test").Frame.center);
            Assert.AreEqual("touch-test",Ui.Page.Name);
        }
    }
}
