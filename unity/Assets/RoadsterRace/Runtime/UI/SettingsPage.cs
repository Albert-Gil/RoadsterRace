using RoadsterRace.Game.Saves;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>Settings from Home and race setup: sound, race camera, graphics and the touch test. Every choice applies at once.</summary>
    public sealed class SettingsPage : Page
    {
        private static readonly string[] Cameras = { "Follow", "Whole course" }, Qualities = { "Auto", "Low", "Medium", "High" };
        private static readonly GraphicsChoice[] Choices = { GraphicsChoice.Auto,GraphicsChoice.Low,GraphicsChoice.Medium,GraphicsChoice.High };

        public override string Name => "settings";

        protected override void Build()
        {
            Inside(false,F.Landscape ? 12 : 20);
            var head = Head(Safe);
            Band(head,"Settings");
            Round(head,"close","Close settings",App.Back);
            HomeButton(head);
            var list = List(Safe);
            list.Fill();
            var columns = Box(list,F.Landscape,24);
            var left = Box(columns,false,8);
            var right = Box(columns,false,8);
            if (F.Landscape) { left.Fill(); right.Fill(); }

            Title(left,"Audio",true);
            Switch(left,"sound","Sound",() => App.Sound,App.SetSound);
            Note(left,"Engine, effects and menu music.");
            Title(left,"Race camera");
            Choice(left,Cameras,new[] { "Race camera: Follow","Race camera: Whole course" },() => App.Settings.FollowCamera ? 0 : 1,i => App.Settings.FollowCamera = i == 0,48,F.Grown(15));
            Label reset = null;
            Setting(left,null,"Reset race zoom","Reset race zoom",() =>
            {
                App.Settings.ZoomFactor = 1;
                reset.text = "Race zoom reset.";
                reset.style.display = DisplayStyle.Flex;
                App.Refresh();
                ScreenReader.Say(reset.text);
            });
            reset = Caption(left,"");
            reset.style.display = DisplayStyle.None;

            Title(right,"Device",F.Landscape);
            Icon(Setting(right,null,"Touch test","Touch test",App.OpenTouchTest),"go",24,Look.Muted);
            Note(right,"Check that four players can press at once.");
            if (App.TestBuild) Icon(Setting(right,null,"Test scene","Test scene",App.OpenTestScene),"go",24,Look.Muted);
            Title(right,"Graphics");
            Choice(right,Qualities,new[] { "Graphics: Auto","Graphics: Low","Graphics: Medium","Graphics: High" },
                () => System.Array.IndexOf(Choices,App.Settings.Graphics),i => App.SetGraphics(Choices[i]),48,F.Grown(15,F.Landscape ? 1.2f : UiFrame.LargestText));
            var note = Note(right,App.GraphicsNote);
            OnRefresh(() => note.text = App.GraphicsNote);
        }

        private void Title(VisualElement parent, string text, bool first = false)
        {
            var title = Write(parent,text,F.Grown(15));
            if (!first) title.style.paddingTop = 12;
            if (!first) title.style.height = title.style.height.value.value+12;
            Item(UiKind.Header,title,text);
        }

        private Label Note(VisualElement parent, string text)
        {
            var note = Paragraph(parent,text,Look.Caption,Look.Muted);
            Item(UiKind.Text,note,text,null,() => note.text);
            return note;
        }
    }
}
