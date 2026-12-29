using UnityEngine;

namespace RoadsterRace.Runtime.Venues
{
    /// <summary>
    /// What smooth surfaces reflect, and the one repeating picture behind clouds, water and smoke. The picture is made
    /// once when the app starts, so there is no file and no licence. It never reaches the race.
    /// </summary>
    public static class VenueSky
    {
        public const int Size = 256;
        /// <summary>Where the sea ends: also the empty background, so that no edge shows.</summary>
        public static readonly Color32 SeaHaze = new Color32(132,178,196,255);
        private static Texture2D _noise;

        /// <summary>A circuit without baked scenery (Snowy Tahoe until U3.4.2) still needs light for the cars.</summary>
        public static void Snow()
        {
            Shader.SetGlobalVector("_VenueSun",new Vector4(1.18f,1.14f,1.05f,.34f));
            Shader.SetGlobalVector("_VenueSunShine",Vector4.one);
            Shader.SetGlobalVector("_VenueSky",new Vector4(.52f,.57f,.64f));
            Shader.SetGlobalVector("_VenueSkyShine",Vector4.one*.5f);
            Shader.SetGlobalVector("_VenueGround",new Vector4(.44f,.47f,.52f));
            Shader.SetGlobalVector("_VenueFinish",new Vector4(1.05f,1.08f));
            Shader.SetGlobalVector("_VenueBright",Vector4.zero);
            Shader.SetGlobalVector("_VenueMiddle",new Vector4(1,1,1,1.06f));
            Shader.SetGlobalVector("_VenueDark",Vector4.zero);
            Show(new Color(.16f,.32f,.60f),new Color(.72f,.82f,.92f),new Color(.55f,.60f,.66f),Vector4.zero);
        }

        /// <summary>The empty background of a circuit, so that the edge of its ground or water does not show.</summary>
        public static Color32 Haze(string circuit) => circuit switch
        {
            "san-diego-fleet" => new Color32(146,180,196,255),
            "lax" => new Color32(178,196,196,255),
            _ => SeaHaze,
        };

        /// <summary>The sky over a circuit with baked scenery. The sun and the light from the sky come with the bake.</summary>
        public static void Of(string circuit)
        {
            Shader.SetGlobalVector("_VenueHaze",((Color)Haze(circuit)).linear);
            if (circuit == "san-diego-fleet") Harbour();
            else if (circuit == "lax") Airport();
            else Coast();
        }

        /// <summary>A late, clear morning over a naval base: steel mirrors a paler sky than Newport's sand.</summary>
        private static void Harbour() =>
            Show(new Color(.13f,.29f,.54f),new Color(.58f,.69f,.78f),new Color(.10f,.17f,.22f),new Vector4(.24f,.6f));

        /// <summary>A bright, dry day over wide paving.</summary>
        private static void Airport() =>
            Show(new Color(.15f,.30f,.55f),new Color(.62f,.70f,.76f),new Color(.24f,.25f,.22f),new Vector4(.28f,.6f));

        /// <summary>A clear day by the sea.</summary>
        private static void Coast()
        {
            Show(new Color(.12f,.28f,.56f),new Color(.50f,.64f,.76f),new Color(.27f,.25f,.21f),new Vector4(.34f,.6f));
        }

        /// <param name="air">How dark a cloud's shade is, and how much the edge of the picture darkens. Zero where the ground does not show it yet.</param>
        private static void Show(Color zenith, Color horizon, Color land, Vector4 air)
        {
            Shader.SetGlobalVector("_VenueZenith",zenith);
            Shader.SetGlobalVector("_VenueHorizon",horizon);
            Shader.SetGlobalVector("_VenueLand",land);
            Shader.SetGlobalVector("_VenueAir",air);
            Shader.SetGlobalVector("_VenueWarm",new Vector4(1.03f,1.00f,.98f));
            Shader.SetGlobalVector("_VenueCool",new Vector4(.88f,.97f,1.16f));
            Shader.SetGlobalTexture("_VenueNoise",Noise());
        }

        /// <summary>Red: clouds. Green: crests (thin lines between cells). Blue and alpha: the slope of a small sea. Repeats without a seam.</summary>
        public static Texture2D Noise()
        {
            if (_noise) return _noise;
            var pixels = new Color32[Size*Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (float)x/Size, v = (float)y/Size;
                    float cloud = 0, share = .5f;
                    for (int octave = 0, cells = 4; octave < 5; octave++, cells *= 2, share *= .5f) cloud += Value(u,v,cells,octave)*share;
                    var slope = Slope(u,v);
                    pixels[y*Size+x] = new Color32(Byte(cloud/.97f),Byte(Crest(u,v,9)),Byte(slope.x*.5f+.5f),Byte(slope.y*.5f+.5f));
                }
            _noise = new Texture2D(Size,Size,TextureFormat.RGBA32,true,true)
                { name = "Venue noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            _noise.SetPixels32(pixels);
            _noise.Apply(true,true);
            return _noise;
        }

        private static byte Byte(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v)*255);

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x*374761393 + y*668265263 + seed*1274126177);
            h = (h ^ (h >> 13))*1274126177;
            return ((h ^ (h >> 16)) & 0xffff)/65535f;
        }

        private static float Value(float u, float v, int cells, int seed)
        {
            float x = u*cells, y = v*cells;
            int i = (int)x, j = (int)y;
            float a = x-i, b = y-j;
            a = a*a*a*(a*(a*6-15)+10); b = b*b*b*(b*(b*6-15)+10);
            int right = (i+1)%cells, above = (j+1)%cells;
            return Mathf.Lerp(Mathf.Lerp(Hash(i,j,seed),Hash(right,j,seed),a),Mathf.Lerp(Hash(i,above,seed),Hash(right,above,seed),a),b);
        }

        // The narrow border between cells, as light makes on shallow water.
        private static float Crest(float u, float v, int cells)
        {
            float x = u*cells, y = v*cells, first = 9, second = 9;
            for (int j = (int)y-1; j <= (int)y+1; j++)
                for (int i = (int)x-1; i <= (int)x+1; i++)
                {
                    int ci = (i+cells)%cells, cj = (j+cells)%cells;
                    float dx = i+Hash(ci,cj,11)-x, dy = j+Hash(ci,cj,17)-y, d = Mathf.Sqrt(dx*dx+dy*dy);
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
            return Mathf.Pow(1-Mathf.Clamp01((second-first)*1.6f),3);
        }

        // Whole waves across the picture in several directions, so it repeats.
        private static readonly int[] Along = { 3,-2,5,1,-4,7,2,-6,9,-3,4,11 }, Across = { 1,4,2,-6,5,3,9,-4,-2,10,-9,6 };
        private static Vector2 Slope(float u, float v)
        {
            var sum = Vector2.zero;
            for (int i = 0; i < Along.Length; i++)
            {
                var way = new Vector2(Along[i],Across[i]);
                float wave = Mathf.Cos(2*Mathf.PI*(way.x*u+way.y*v)+i*2.4f), size = way.magnitude;
                sum += way/size*(wave/Mathf.Sqrt(size));
            }
            return sum*.38f;
        }
    }
}
