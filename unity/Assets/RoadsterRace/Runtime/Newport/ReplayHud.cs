using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    public sealed class ReplayHud
    {
        private readonly Font _font = Resources.Load<Font>("Newport/Barlow-SemiBold");
        private readonly Texture2D _circle;
        private GUIStyle _style;
        private static readonly Color Panel = new Color32(13,20,27,232);
        private static readonly Color Accent = new Color32(217,48,58,255);

        public ReplayHud(SceneMeshes assets)
        {
            _circle = assets.Own(new Texture2D(192,192,TextureFormat.RGBA32,false));
            for (int y = 0; y < 192; y++)
            for (int x = 0; x < 192; x++)
            {
                float a = Mathf.Clamp01(96 - new Vector2(x-95.5f,y-95.5f).magnitude);
                _circle.SetPixel(x,y,new Color(1,1,1,a));
            }
            _circle.Apply(false,true);
        }

        public void Draw(Controls layout, TouchOwners touches, int cars, Color paint, bool muted, bool stats, string message, bool tahoe, RenderTier tier, string refresh = "60", bool live = false, string corpus = "Corpus", bool corpusRunning = false, bool msaa = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = _font, padding = new RectOffset() };
            float u = layout.Unit;
            Color previous = GUI.color;
            GUI.color = Color.white;
            if (stats) GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,
                ScaleMode.StretchToFill,true,0,new Color(0,0,0,.68f),0,0);

            void Button(Control key, string title, bool pad = false, bool active = false)
            {
                Rect r = Controls.Flip(layout[key],Screen.height);
                bool down = touches.Held(key);
                Color fill = pad ? (cars == 1 ? Accent : paint) : active ? Accent : Panel;
                if (down) fill = Color.Lerp(fill,Color.black,.42f);
                if (pad)
                {
                    GUI.DrawTexture(r,_circle,ScaleMode.StretchToFill,true,0,down ? Color.white : fill,0,0);
                    r = Rect.MinMaxRect(r.x+3*u,r.y+3*u,r.xMax-3*u,r.yMax-3*u);
                    GUI.DrawTexture(r,_circle,ScaleMode.StretchToFill,true,0,Panel,0,0);
                    r = Rect.MinMaxRect(r.x+2*u,r.y+2*u,r.xMax-2*u,r.yMax-2*u);
                }
                GUI.DrawTexture(r,pad ? _circle : Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,fill,0,pad ? 0 : 11*u);
                _style.fontSize = Mathf.RoundToInt((pad ? 12 : 14)*u);
                _style.normal.textColor = pad && cars > 1 && !down ? Panel : Color.white;
                GUI.Label(r,title,_style);
            }

            Button(Control.Stats,stats ? "Close" : "Stats",false,stats);
            if (stats)
            {
                Button(Control.Tier,"Tier · " + tier);
                Button(Control.Refresh,"Rate · " + refresh,false,refresh != "60");
                Button(Control.Corpus,corpus,false,corpusRunning);
                Button(Control.Msaa,"MSAA · " + (msaa ? "4x" : "off"),false,msaa);
                Button(Control.Home,"Home");
            }
            else
            {
                Button(Control.Cars,cars == 1 ? "1 car" : "4 cars");
                Button(Control.Audio,muted ? "Muted" : "Sound");
                Button(Control.Circuit,tahoe ? "Newport" : "Tahoe");
                if (tahoe) Button(Control.Live,live ? "Replay" : "Live",false,live);
                else Button(Control.Trace,touches.Trace.Complete ? "Share" : "Trace",false,touches.Trace.Complete);
                Button(Control.Thrust,"P1\nTHRUST",true);
                Button(Control.Hop,"P1\nHOP",true);
                if (message.Length > 0)
                {
                    var r = new Rect(layout.Safe.center.x-100*u,Screen.height-layout.Safe.y-36*u,168*u,32*u);
                    GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Panel,0,10*u);
                    _style.normal.textColor = Color.white;
                    GUI.Label(r,message,_style);
                }
            }
            GUI.color = previous;
        }
    }
}
