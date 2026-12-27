using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>PAR-038: what was going on has failed. One way out, to Home, where nothing of it is left; it does not repeat what failed.</summary>
    public sealed class ErrorPage : Page
    {
        public override string Name => "error";

        protected override void Build()
        {
            Inside(false,16);
            Band(Head(Safe),"A quick pit stop");
            var middle = Box(Safe,false,12);
            middle.Fill();
            middle.style.justifyContent = Justify.Center;
            if (F.Landscape) { middle.style.alignSelf = Align.Center; middle.style.width = 440; }
            var title = Display(middle,"Something broke.",F.Grown(Look.Title,1.25f));
            Item(UiKind.Header,title,"Something broke.");
            Notice(middle,"The race could not go on. Try again takes you to Home. Your settings are kept.");
            Main(middle,"Try again","Try again",App.GoHome);
        }
    }
}
