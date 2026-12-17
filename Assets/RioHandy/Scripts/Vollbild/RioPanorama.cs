using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    // One static mesh per illustration. Coordinates are normalized except for circular features.
    [RequireComponent(typeof(CanvasRenderer))]
    public class RioPanorama : MaskableGraphic
    {
        public enum Motif { Day, Night, Dawn, Tram, Radio, Lighthouse, House, Rain, Car, Hatch, Bank, Coin, Sun, Sail, Birds, Bridge, Product }
        public Motif motif;
        public int paint;
        public RioShopArtikel item;
        VertexHelper mesh;
        Rect bounds;
        float ratio;
        static Color C(int rgb) => RioHandyFarben.Hex(rgb);

        void V(float x, float y, Color color) =>
            mesh.AddVert(new Vector3(bounds.xMin + x * bounds.width, bounds.yMin + y * bounds.height), color, Vector2.zero);

        void RectBand(float x, float y, float w, float h, Color bottom, Color top, float left = 0, float right = 0)
        {
            int n = mesh.currentVertCount;
            V(x,y,bottom); V(x + left,y + h,top); V(x + w - right,y + h,top); V(x + w,y,bottom);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n,n+2,n+3);
        }

        void Box(float x, float y, float w, float h, int color, float left = 0, float right = 0) =>
            RectBand(x,y,w,h,C(color),C(color),left,right);

        void Line(float x, float y, float u, float v, float width, Color color)
        {
            var d = new Vector2((v-y)*ratio,x-u).normalized * (width*.5f);
            int n = mesh.currentVertCount;
            V(x+d.x*ratio,y+d.y,color); V(x-d.x*ratio,y-d.y,color);
            V(u-d.x*ratio,v-d.y,color); V(u+d.x*ratio,v+d.y,color);
            mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
        }

        void Oval(float x, float y, float rx, float ry, Color center, Color edge, int count=36)
        {
            int n = mesh.currentVertCount;
            V(x,y,center);
            for (int i=0; i<=count; i++)
            {
                float a = -i*2*Mathf.PI/count;
                V(x+Mathf.Cos(a)*rx,y+Mathf.Sin(a)*ry,edge);
                if (i>0) mesh.AddTriangle(n,n+i,n+i+1);
            }
        }

        void Disc(float x,float y,float radius,int color) =>
            Oval(x,y,radius*ratio,radius,C(color),C(color));

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            bounds = rectTransform.rect;
            if (bounds.width < 1 || bounds.height < 1) return;
            mesh = vh;
            ratio = bounds.height / bounds.width;
            switch (motif)
            {
                case Motif.Car: case Motif.Hatch: Vehicle(); break;
                case Motif.Bank: Card(); break;
                case Motif.Coin: Coin(); break;
                case Motif.Product: Product(); break;
                case Motif.Birds:
                    for (int i=0;i<3;i++)
                    {
                        float x=.14f+i*.32f,y=i==1?.34f:.57f;
                        Line(x-.1f,y+.15f,x,y,.045f,color);
                        Line(x,y,x+.11f,y+.13f,.045f,color);
                    }
                    break;
                default: Bay(); break;
            }
            mesh = null;
        }

        void Bay()
        {
            bool day = motif is Motif.Day or Motif.Sun or Motif.Sail;
            bool night = motif is Motif.Night or Motif.Radio;
            bool dusk = motif is Motif.Dawn or Motif.Tram or Motif.House;
            int sky = day ? 0x0067DE : night ? 0x0C0914 : dusk ? 0x512164 : 0x102956;
            int light = day ? 0x63EFF9 : night ? 0x9E1935 : dusk ? 0xFF9856 : 0x53B0C7;
            int far = day ? 0x339AC9 : night ? 0x4F1729 : dusk ? 0xAC455A : 0x285378;
            int mid = day ? 0x096897 : night ? 0x301426 : dusk ? 0x632C50 : 0x173254;
            int front = day ? 0x053D6C : night ? 0x130F1B : dusk ? 0x251936 : 0x0C1C3A;
            int lamp = day ? 0xC4F9F4 : night ? 0xFF755C : 0xFFD58D;
            RectBand(0,.22f,1,.78f,C(light),C(sky));
            var random = new System.Random(1709 + (int)motif);
            float R() => (float)random.NextDouble();
            if (!day)
                for(int i=0;i<65;i++) Box(.01f+R()*.98f,.48f+R()*.5f,.005f*ratio,.005f,i%3==0 ? lamp : far);
            bool masthead=motif is Motif.Day or Motif.Night;
            float sx=masthead ? (ratio>.35f?.142f:.165f) : .732f;
            if (motif != Motif.Rain)
            {
                Oval(sx,masthead?.51f:.67f,.33f*ratio,.33f,RioUiAlpha(lamp,.62f),RioUiAlpha(lamp,0));
                Disc(sx,masthead?.51f:.67f,masthead?.093f:.123f,night?0xFF4650:0xFFE584);
            }
            for(int i=0;i<12;i++)
            {
                float x=.01f+R()*.76f,y=.55f+R()*.4f;
                Color cloud=RioUiAlpha(day?0xFFFFFF:light,day?.5f:.22f);
                RectBand(x,y,.04f+R()*.15f,.006f+R()*.011f,cloud,cloud,.018f,.012f);
            }
            for(int i=0;i<3;i++)
            {
                int col=i==0?far:i==1?mid:front;
                for(int j=0;j<21;j++)
                {
                    float x=j*.045f, a=i*.97f+j*.52f;
                    float h=.24f+.13f*Mathf.Cos(a)+.045f*Mathf.Sin(2.5f*a)-i*.065f;
                    Box(x,.218f,.10f,Mathf.Max(.035f,h),col,.04f,.04f);
                }
            }
            // Coastal headlands and the lookout above the city.
            Box(.015f,.22f,.33f,.41f,mid,.13f,.135f);
            Box(.103f,.22f,.19f,.43f,mid,.044f,.122f);
            Box(.56f,.22f,.44f,.355f,mid,.24f,.18f);
            Box(.666f,.22f,.29f,.38f,mid,.139f,.126f);
            Box(.812f,.58f,.012f,.177f,front,.004f,.003f);
            Box(.818f-.076f*ratio,.714f,.152f*ratio,.019f,front);
            Disc(.818f,.754f,.016f,front);
            for(int i=0;i<78;i++)
            {
                float x=i/78f,h=.038f+R()*.145f;
                int col=i%3==0?mid:front;
                Box(x,.212f,.0128f,h,col);
                for(int j=0;j<5;j++)
                    if (R()>.47f) Box(x+.002f+(j%2)*.005f,.22f+(j/2)*.01f+h*.35f,.0028f,.008f,lamp);
            }
            RectBand(0,0,1,.22f,C(day?0x0076B9:front),C(day?0x12D2D1:mid));
            for(int i=0;i<82;i++)
            {
                float x=R()*.961f,y=.01f+R()*.198f;
                var c=RioUiAlpha(Mathf.Abs(sx-x)<.048f?lamp:light,.22f+R()*.58f);
                RectBand(x,y,.004f+R()*.032f,.003f+R()*.005f,c,c);
            }
            if (motif is Motif.Day or Motif.Night or Motif.Dawn or Motif.Sun)
            {
                Palm(.024f,1,front);
                Palm(.972f,-1,front);
            }
            if (motif == Motif.Rain)
                for(int i=0;i<120;i++)
                {
                    float x=.04f+R()*.94f,y=.11f+R()*.87f;
                    Line(x,y,x-.024f,y-.084f,.003f,RioUiAlpha(0xFFFFFF,.44f));
                }
            if (motif is Motif.Lighthouse or Motif.Sail)
            {
                if(motif==Motif.Lighthouse)
                {
                    Box(.14f,.10f,.13f,.51f,0xFFE2BE,.031f,.031f);
                    Box(.157f,.58f,.096f,.104f,front);
                    Box(.18f,.61f,.05f,.044f,lamp);
                    Box(.137f,.68f,.136f,.09f,0xE14144,.068f,.068f);
                }
                Box(.49f,.065f,.24f,.08f,front,-.046f,-.046f);
                Box(.608f,.145f,.006f,.45f,front);
                Box(.46f,.17f,.14f,.41f,0xFFF3D1,.14f,0);
                Box(.627f,.17f,.096f,.29f,lamp,0,.096f);
            }
            if (motif==Motif.Radio)
            {
                for(int i=0;i<4;i++) Disc(.3f,.65f,.29f-i*.069f,i%2==0?0xFF485D:mid);
                Box(.21f,.01f,.18f,.65f,front,.088f,.088f);
                Disc(.30f,.65f,.042f,0xFFF1B6);
            }
            if (motif is Motif.Tram or Motif.House)
            {
                bool tram=motif==Motif.Tram;
                if(tram) Line(0,.91f,1,.73f,.012f,C(front));
                Box(.11f,.03f,.59f,.064f,front);
                Box(.13f,.096f,.55f,.39f,tram?0xFFAA2E:0xD75F51);
                Box(.09f,.48f,.63f,tram?.06f:.2f,front,.11f,.11f);
                for(int j=0;j<4;j++) Box(.157f+j*.13f,.277f,.104f,.16f,tram?0x342347:j==2?0x40BFFF:0xFFE7A2);
                if(tram)
                {
                    Line(.38f,.54f,.56f,.82f,.02f,C(front));
                    Box(.13f,.21f,.55f,.03f,0xB43023);
                    Disc(.19f,.15f,.032f,0xFFF7B2); Disc(.62f,.15f,.032f,0xFFF7B2);
                }
                else Box(.3f,.042f,.1f,.19f,front);
            }
            if (motif==Motif.Bridge)
            {
                for(int i=0;i<2;i++)
                {
                    float x=.24f+i*.52f;
                    Box(x,.024f,.018f,.64f,front);
                    for(int j=-4;j<=4;j++) Line(x+.009f,.62f,x+.053f*j,.22f,.007f,C(lamp));
                }
                Box(0,.18f,1,.05f,front);
            }
        }

        static Color RioUiAlpha(int rgb, float alpha) => RioHandyFarben.A(C(rgb),alpha);

        // Produktbild fuer armas.sub (Submundo): dunkles Studio, rotes Licht, Silhouette je Warenart.
        // Premium (ab Rang 3) mit goldenen statt roten Akzenten.
        void WaffenBild(RioWaffenArtikel w)
        {
            int kenn=0;
            foreach(char ch in w.Id) kenn=kenn*31+ch;
            kenn&=0x7FFFFFFF;
            float v=(kenn%100)/100f;
            int akzent=w.rangNoetig>=3?0xD8B25A:0xCD163B;
            const int Metall=0x56525F, Kante=0xB4B0BC, Dunkel=0x302C37;

            // Studio: Verlauf, rotes Licht von hinten, Boden mit Lichtkante, Schatten
            RectBand(0,0,1,1,C(0x0B0A0E),C(0x1F1C25));
            Oval(.5f,.58f,.62f,.55f,RioUiAlpha(akzent,.30f),RioUiAlpha(akzent,0));
            RectBand(0,0,1,.16f,C(0x060508),C(0x131118));
            Box(0,.156f,1,.008f,akzent);
            Oval(.5f,.13f,.34f,.035f,RioUiAlpha(0x000000,.65f),RioUiAlpha(0x000000,0));

            switch(w.PlatzhalterForm)
            {
                case RioPlatzhalterForm.Smg:
                {
                    Box(.06f,.43f,.05f,.15f,Metall);
                    Line(.1f,.55f,.22f,.53f,.035f,C(Metall));
                    Line(.1f,.45f,.22f,.49f,.03f,C(Metall));
                    Box(.2f,.46f,.46f+.06f*v,.13f,Metall);
                    Box(.2f,.582f,.46f+.06f*v,.012f,Kante);
                    Box(.66f+.06f*v,.5f,.16f,.045f,Dunkel);
                    RectBand(.42f,.2f,.07f,.27f,C(Dunkel),C(Metall),.02f,-.02f);
                    RectBand(.27f,.26f,.08f,.21f,C(Dunkel),C(Metall),.025f,-.025f);
                    Line(.33f,.36f,.4f,.42f,.02f,C(Kante));
                    Box(.3f,.5f,.08f,.03f,akzent);
                    break;
                }
                case RioPlatzhalterForm.Gewehr:
                {
                    RectBand(.03f,.4f,.15f,.17f,C(Dunkel),C(Metall),0,.03f);
                    Box(.16f,.47f,.5f,.11f,Metall);
                    Box(.16f,.572f,.5f,.01f,Kante);
                    Box(.47f,.46f,.21f,.1f,Dunkel);
                    for(int i=0;i<4;i++) Box(.49f+i*.045f,.49f,.025f,.04f,Metall);
                    Box(.68f,.51f,.25f+.04f*v,.03f,Metall);
                    Box(.9f+.04f*v,.505f,.03f,.045f,Dunkel);
                    RectBand(.4f,.22f,.075f,.26f,C(Dunkel),C(Metall),-.03f,.03f);
                    RectBand(.27f,.27f,.075f,.21f,C(Dunkel),C(Metall),.025f,-.025f);
                    Box(.3f,.6f,.17f,.05f,Dunkel);
                    Box(.29f,.61f,.02f,.03f,akzent);
                    Box(.46f,.61f,.02f,.03f,akzent);
                    break;
                }
                case RioPlatzhalterForm.Munition:
                {
                    for(int i=0;i<5;i++)
                    {
                        float x=.31f+i*.08f, h=.17f+(i%2)*.02f;
                        Box(x,.49f,.05f,h,0xB88A3E);
                        Box(x+.008f,.49f,.012f,h,0xE2C27A);
                        RectBand(x,.49f+h,.05f,.06f,C(0x9C6B33),C(0xC98C4A),.012f,.012f);
                    }
                    Box(.27f,.24f,.46f,.27f,Metall);
                    Box(.27f,.5f,.46f,.012f,Kante);
                    Box(.27f,.33f,.46f,.06f,akzent);
                    Box(.31f,.27f,.12f,.03f,Kante);
                    break;
                }
                case RioPlatzhalterForm.Weste:
                {
                    RectBand(.3f,.24f,.4f,.42f,C(Dunkel),C(Metall),.02f,.02f);
                    Box(.32f,.64f,.09f,.12f,Metall);
                    Box(.59f,.64f,.09f,.12f,Metall);
                    RectBand(.42f,.56f,.16f,.12f,C(0x15131A),C(0x1F1C25),-.02f,-.02f);
                    for(int i=0;i<3;i++)
                    {
                        Box(.335f+i*.115f,.28f,.1f,.12f,Dunkel);
                        Box(.335f+i*.115f,.39f,.1f,.012f,Kante);
                    }
                    Box(.3f,.46f,.4f,.03f,akzent);
                    break;
                }
                default:
                {
                    // Pistole: Schlitten, Rahmen, schraeger Griff, Abzugsbuegel
                    float l=.44f+.1f*v;
                    Box(.27f,.52f,l,.12f,Metall);
                    Box(.27f,.632f,l,.012f,Kante);
                    for(int i=0;i<4;i++) Box(.29f+i*.025f,.54f,.01f,.08f,Dunkel);
                    Box(.27f+l,.555f,.025f,.05f,Dunkel);
                    Box(.3f,.46f,l-.06f,.07f,Dunkel);
                    RectBand(.28f,.22f,.14f,.25f,C(Dunkel),C(Metall),.05f,-.05f);
                    Line(.43f,.46f,.45f,.38f,.02f,C(Kante));
                    Line(.45f,.38f,.52f,.38f,.02f,C(Kante));
                    Line(.52f,.38f,.53f,.46f,.02f,C(Kante));
                    Box(.31f,.3f,.05f,.04f,akzent);
                    break;
                }
            }
        }

        // Produktbilder fuer den Katalog-Shop (Autohaus, Verstecke, Daten & Bauplaene).
        void KatalogBild(RioKatalogArtikel k,int farbe)
        {
            var art=k.bildArt;
            // Kennzahl aus der Artikel-Kennung: jedes Bild bekommt eigene Details (Fenster, Stempel, Raeume)
            int kenn=0;
            foreach(char ch in k.Id) kenn=kenn*31+ch;
            kenn&=0x7FFFFFFF;
            switch(art)
            {
                case RioKatalogArtikel.BildArt.Auto:
                case RioKatalogArtikel.BildArt.Kombi:
                    // Showroom: Wand, Lichtkegel, gekachelter Boden
                    RectBand(0,.3f,1,.7f,C(0x2B3346),C(0x4F5D7A));
                    for(int i=0;i<3;i++) Oval(.2f+i*.3f,.98f,.16f,.5f,RioUiAlpha(0xFFF4D6,.18f),Color.clear);
                    RectBand(0,0,1,.3f,C(0x151922),C(0x323A4C));
                    for(int i=0;i<9;i++) Line(i/8f,0,.5f+(i/8f-.5f)*.55f,.3f,.004f,RioUiAlpha(0xFFFFFF,.08f));
                    motif=art==RioKatalogArtikel.BildArt.Auto?Motif.Car:Motif.Hatch;
                    paint=farbe;
                    var b=bounds; float r=ratio;
                    Vehicle();
                    bounds=b; ratio=r;
                    motif=Motif.Product;
                    break;
                case RioKatalogArtikel.BildArt.Versteck:
                    motif=Motif.Night; Bay(); motif=Motif.Product;
                    // Flacher Bau in der Farbe des Artikels, Rolltor, ein Fenster brennt, Zaun davor.
                    // Fensterlage und Aufbau je Artikel verschieden (aus der Kennung), damit nicht alle gleich aussehen.
                    float fx=.56f+(kenn%3)*.07f, fh=.1f+(kenn/3%2)*.04f;
                    // Nachts: Artikelfarbe deutlich abgedunkelt
                    int wand=0x2A2630;
                    if(farbe!=0) wand=(((farbe>>16&0xFF)*11/20)<<16)|(((farbe>>8&0xFF)*11/20)<<8)|((farbe&0xFF)*11/20);
                    Box(.18f,.06f,.64f,.38f,wand);
                    Box(.15f,.43f,.70f,.04f,0x1B1820,.02f,.02f);
                    if(kenn/6%2==0) Box(.52f,.47f,.22f,.12f,0x1F1C25);
                    Box(.24f,.06f,.26f,.25f,0x4A4552);
                    for(int i=0;i<6;i++) Box(.245f,.08f+i*.038f,.25f,.012f,0x35313C);
                    Box(fx,.22f,.14f,fh,0xFFB347);
                    Oval(fx+.07f,.22f+fh*.5f,.16f,.14f,RioUiAlpha(0xFFB347,.25f),Color.clear);
                    for(int i=0;i<14;i++) Line(.02f+i*.07f,.02f,.02f+i*.07f,.17f,.006f,RioUiAlpha(0x0B090E,.9f));
                    Line(0,.15f,1,.15f,.006f,C(0x0B090E)); Line(0,.07f,1,.07f,.006f,C(0x0B090E));
                    break;
                case RioKatalogArtikel.BildArt.Waffenlager:
                    RectBand(0,0,1,1,C(0x15131A),C(0x2E2A33));
                    Oval(.5f,1,.4f,.55f,RioUiAlpha(0xFFE2AD,.16f),Color.clear);
                    Box(.06f,.12f,.88f,.025f,0x4A4450); Box(.06f,.48f,.88f,.025f,0x4A4450);
                    for(int i=0;i<4;i++)
                    {
                        float x=.09f+i*.21f;
                        Box(x,.145f,.18f,.16f,farbe); Box(x,.27f,.18f,.035f,0x23202A);
                        Line(x+.03f,.2f,x+.15f,.2f,.012f,RioUiAlpha(0xFFFFFF,.35f));
                        Box(x+.02f,.505f,.14f,.1f,i%2==0?0x3B4A2C:0x4B3B2C);
                    }
                    for(int i=0;i<5;i++) Line(.12f+i*.17f,.66f,.2f+i*.17f,.92f,.018f,C(0x0C0B0F));
                    break;
                case RioKatalogArtikel.BildArt.Labor:
                    RectBand(0,0,1,1,C(0x0E1510),C(0x1E2E24));
                    Oval(.5f,.45f,.5f,.45f,RioUiAlpha(0x5CFF8A,.14f),Color.clear);
                    Box(.05f,.08f,.9f,.06f,0x3E4A44); Box(.1f,0,.03f,.08f,0x2A332E); Box(.87f,0,.03f,.08f,0x2A332E);
                    for(int i=0;i<4;i++)
                    {
                        float x=.2f+i*.2f, h=.18f+(i%2)*.08f;
                        Oval(x,.2f,.07f,.07f,C(i==1?0x5CFF8A:0x9BE7FF),C(0x2C6E57));
                        Box(x-.018f,.25f,.036f,h,0xBFD8D0);
                        Box(x-.024f,.25f+h,.048f,.02f,0x7C9089);
                    }
                    Line(.06f,.82f,.94f,.82f,.008f,RioUiAlpha(0xFFFFFF,.15f));
                    break;
                case RioKatalogArtikel.BildArt.Akte:
                    // Tisch in der Artikelfarbe, Mappe darauf; mal mit Foto, mal als Tabelle
                    RectBand(0,0,1,1,Color.Lerp(C(farbe!=0?farbe:0x4A3A30),Color.black,.6f),C(farbe!=0?farbe:0x4A3A30));
                    Box(.2f,.1f,.6f,.78f,0xC9A66B,.0f,.04f);
                    Box(.24f,.14f,.52f,.66f,0xF4EFE6);
                    if(kenn%2==0)
                    {
                        Box(.28f,.52f,.18f,.22f,0x8A8F99);
                        Disc(.37f,.66f,.045f,0x4D525C); Box(.31f,.52f,.12f,.08f,0x4D525C,.03f,.03f);
                        for(int i=0;i<6;i++) Line(.5f,.72f-i*.05f,.72f,.72f-i*.05f,.01f,RioUiAlpha(0x2A2A2A,.5f));
                    }
                    else
                    {
                        // Tabelle: Spalten und Zeilen, eine Zeile markiert
                        Box(.28f,.7f,.44f,.05f,0x2A2A2A);
                        for(int i=0;i<5;i++) Line(.28f,.66f-i*.045f,.72f,.66f-i*.045f,.006f,RioUiAlpha(0x2A2A2A,.35f));
                        Line(.43f,.48f,.43f,.75f,.006f,RioUiAlpha(0x2A2A2A,.35f)); Line(.58f,.48f,.58f,.75f,.006f,RioUiAlpha(0x2A2A2A,.35f));
                        Box(.28f,.57f+(kenn/2%3)*.045f,.44f,.035f,0xFFE066);
                    }
                    for(int i=0;i<4;i++) Line(.28f,.42f-i*.06f,.72f,.42f-i*.06f,.01f,RioUiAlpha(0x2A2A2A,.4f));
                    if(kenn/4%2==0) Box(.46f,.17f,.28f,.07f,0xC21A2E,.01f,.01f);
                    else Box(.27f,.17f,.3f,.07f,0x1F6FD1,.01f,.01f);
                    break;
                case RioKatalogArtikel.BildArt.Bauplan:
                    RectBand(0,0,1,1,C(0x0B2A55),C(0x154A8A));
                    for(int i=1;i<20;i++) Line(i/20f,0,i/20f,1,.002f,RioUiAlpha(0xFFFFFF,.1f));
                    for(int i=1;i<10;i++) Line(0,i/10f,1,i/10f,.003f,RioUiAlpha(0xFFFFFF,.1f));
                    Color w=RioUiAlpha(0xE8F4FF,.9f);
                    void Raum(float x,float y,float bw,float bh){Line(x,y,x+bw,y,.008f,w);Line(x+bw,y,x+bw,y+bh,.008f,w);Line(x+bw,y+bh,x,y+bh,.008f,w);Line(x,y+bh,x,y,.008f,w);}
                    // Drei Grundrisse; das rote Kreuz markiert das Ziel
                    float zx=.73f, zy=.62f;
                    switch(kenn%3)
                    {
                        case 0: Raum(.12f,.14f,.46f,.62f); Raum(.58f,.14f,.3f,.34f); Raum(.58f,.48f,.3f,.28f); Raum(.12f,.14f,.2f,.24f); break;
                        case 1: Raum(.12f,.14f,.76f,.3f); Raum(.12f,.44f,.25f,.32f); Raum(.37f,.44f,.26f,.32f); Raum(.63f,.44f,.25f,.32f); zx=.5f; zy=.6f; break;
                        default: Raum(.12f,.14f,.3f,.62f); Raum(.42f,.14f,.46f,.2f); Raum(.42f,.34f,.46f,.42f); Raum(.62f,.48f,.16f,.16f); zx=.7f; zy=.56f; break;
                    }
                    Oval(zx,zy,.06f,.06f,Color.clear,RioUiAlpha(0xFF5A6E,.9f));
                    Line(zx-.07f,zy-.07f,zx+.07f,zy+.07f,.01f,C(0xFF5A6E)); Line(zx-.07f,zy+.07f,zx+.07f,zy-.07f,.01f,C(0xFF5A6E));
                    Line(.12f,.86f,.88f,.86f,.004f,w); Line(.12f,.83f,.12f,.89f,.004f,w); Line(.88f,.83f,.88f,.89f,.004f,w);
                    break;
                default:
                    RectBand(0,0,1,1,C(0x2A2630),C(0x46404F));
                    Box(.3f,.15f,.4f,.45f,farbe,.02f,.02f);
                    Box(.27f,.58f,.46f,.08f,0x23202A);
                    Line(.5f,.15f,.5f,.66f,.03f,RioUiAlpha(0xFFFFFF,.25f));
                    break;
            }
        }

        void Palm(float x,int direction,int ink)
        {
            float d=direction*Mathf.Min(.33f,ratio);
            float top=x+.136f*d;
            Line(x,0,top,.61f,.035f,C(ink));
            for(int i=-2;i<=3;i++)
            {
                float length=.13f+.046f*(i+2);
                float end=Mathf.Clamp01(top+d*length*(i<0?-1:1));
                float h=.57f+.13f*Mathf.Cos(i*1.25f);
                for(int j=0;j<14;j++)
                {
                    float t=j/14f;
                    float X(float f)=>Mathf.Lerp(top,end,f);
                    float Y(float f)=>Mathf.Lerp(.61f,h,f)+.098f*Mathf.Sin(Mathf.PI*f);
                    Line(X(t),Y(t),X(t+.072f),Y(t+.072f),.018f,C(ink));
                    Line(X(t),Y(t),X(t+.115f),Y(t)-.084f*(1-t),.014f,C(ink));
                }
            }
        }

        void Card()
        {
            RectBand(0,0,1,1,C(0x382824),C(0x795442));
            for(int j=0;j<18;j++)
            {
                float y=.02f+j*.035f;
                float Y(float x)=> .05f+y*.72f+.12f*Mathf.Sin(x*8+y*4)+x*.24f;
                for(int i=0;i<39;i++)
                {
                    float x=.46f+i*.014f;
                    Line(x,Y(x),x+.014f,Y(x+.014f),.004f,RioUiAlpha(0xFFDAAF,.36f));
                }
            }
        }

        void Coin()
        {
            Disc(.5f,.5f,.49f,paint);
            Disc(.5f,.5f,.426f,0x16141D);
            Disc(.5f,.5f,.37f,paint);
        }

        void Product()
        {
            if (!item) return;
            Color32 c = item.farbe;
            int baseColor=c.r<<16 | c.g<<8 | c.b;
            if(item is RioImmobilie home)
            {
                motif=home.kategorie==0 ? Motif.Dawn : home.kategorie==1 ? Motif.Day : Motif.Night;
                Bay();
                motif=Motif.Product;
                int floors=home.kategorie==0 ? 5 : home.kategorie==1 ? 2 : 3;
                float w=home.kategorie==0?.33f:.61f;
                float x=.5f-w/2;
                float h=.15f*floors;
                Box(x,.035f,w,h,baseColor);
                Box(x+w,.035f,.09f,h,0x263346);
                if(floors==2) Box(x-.05f,.035f+h,w+.19f,.17f,0x502737,w*.58f,w*.58f);
                else Box(x-.025f,.035f+h,w+.14f,.026f,0xE0B37C);
                for(int f=0;f<floors;f++)
                {
                    float y=.049f+f*.15f;
                    for(int i=0;i<3;i++)
                    {
                        float a=x+.03f+w*.305f*i;
                        Box(a,y,w*.21f,.113f,0x18223D);
                        Box(a+.008f,y+.02f,w*.15f,.083f,(f+i)%3==0?0xFFCA7D:0x6292A3);
                    }
                    if(floors!=2) Box(x-.018f,y-.01f,w+.12f,.021f,0xFFF1CF);
                }
                if(home.garage) Box(x+w*.39f,.033f,w*.54f,.133f,0x151B28);
                return;
            }
            if(item is RioKatalogArtikel k)
            {
                KatalogBild(k,baseColor);
                return;
            }
            if(item is RioWaffenArtikel waffe)
            {
                WaffenBild(waffe);
                return;
            }
            int ink=0x172038;
            RectBand(0,0,1,1,C(0xE2DAD6),C(0xFFF5E9));
            Oval(.5f,.081f,.34f,.045f,RioUiAlpha(ink,.3f),Color.clear);
            int light=0xFFE2AD;
            string id=item.Id;
            if(item.kategorie==0)
            {
                bool tank=id.EndsWith("_verde"),coat=id.EndsWith("_couro");
                if(!tank)
                    foreach(int sign in new[]{-1,1})
                    {
                        float x=.5f+sign*.161f;
                        Line(x,.764f,x+sign*.13f,coat?.19f:.54f,.17f,C(baseColor));
                        if(!coat) Line(x+sign*.078f,.54f,x+sign*.16f,.604f,.016f,RioUiAlpha(ink,.48f));
                    }
                Box(.3f,.145f,.4f,.692f,baseColor,.025f,.025f);
                RectBand(.3f,.145f,.4f,.692f,RioUiAlpha(ink,.27f),Color.clear,.025f,.025f);
                Line(.309f,.17f,.691f,.17f,.009f,RioUiAlpha(light,.38f));
                if(id.Contains("moletom"))
                {
                    Disc(.5f,.81f,.15f,baseColor);
                    Box(.37f,.225f,.26f,.155f,ink,.048f,.048f);
                    for(int i=0;i<2;i++) Box(.46f+i*.077f,.566f,.006f,.2f,light);
                }
                if(!id.Contains("moletom"))
                {
                    // A shallow ribbed neck, cut out against the fabric backdrop.
                    for(int j=0;j<20;j++)
                    {
                        float a=j*Mathf.PI/20, b=(j+1)*Mathf.PI/20;
                        float depth=tank?.122f:.064f;
                        float x=.5f+.069f*Mathf.Cos(a),y=.838f-depth*Mathf.Sin(a);
                        float u=.5f+.069f*Mathf.Cos(b),v=.838f-depth*Mathf.Sin(b);
                        Line(x,y,u,v,.017f,C(ink));
                        RectBand(Mathf.Min(x,u),y+.008f,Mathf.Abs(x-u)+.002f,Mathf.Max(.001f,.839f-y),C(0xF9EEE2),C(0xF9EEE2));
                    }
                }
                else Disc(.5f,.83f,.075f,ink);
                if(id.Contains("floral"))
                {
                    for(int i=0;i<4;i++) for(int j=0;j<4;j++)
                    {
                        float x=.354f+i*.091f,y=.244f+j*.145f;
                        Line(x-.013f,y-.02f,x+.013f,y+.02f,.025f,C(light));
                        Line(x+.013f,y-.02f,x-.013f,y+.02f,.025f,C(light));
                    }
                }
                if(coat)
                {
                    Box(.488f,.145f,.009f,.62f,light);
                    for(int i=0;i<2;i++) Line(.347f+i*.207f,.56f,.44f+i*.207f,.578f,.014f,C(light));
                }
            }
            else if(item.kategorie==1)
            {
                bool shorts=id.Contains("bermuda");
                float foot=shorts?.408f:.113f;
                Box(.31f,.646f,.38f,.25f,baseColor,.013f,.013f);
                Box(.316f,.84f,.368f,.035f,ink);
                Disc(.5f,.854f,.015f,light);
                for(int i=0;i<2;i++)
                {
                    float x=.285f+i*.254f;
                    Box(x,foot,.174f,.679f-foot,baseColor,i==0?.024f:-.036f,i==0?-.036f:.024f);
                    Line(x,foot+.03f,x+.168f,foot+.03f,.009f,C(ink));
                    Line(x+.084f,.651f,x+.084f,foot+.04f,.009f,RioUiAlpha(ink,.32f));
                    if(id.Contains("cargo")) Box(x,.463f,.15f,.13f,ink);
                }
            }
            else if(item.kategorie==2)
            {
                bool slides=id.Contains("chinelo");
                Box(.173f,.18f,.662f,.072f,ink);
                Box(.173f,.252f,.662f,.042f,light);
                Box(.188f,.295f,.64f,slides?.064f:.20f,baseColor,0,.139f);
                if(!slides)
                {
                    Box(.189f,.443f,.412f,id.Contains("bota")?.307f:.153f,baseColor,.024f,.129f);
                    for(int i=0;i<4;i++) Line(.49f+i*.041f,.477f-i*.031f,.515f+i*.041f,.526f-i*.031f,.016f,C(ink));
                    Line(.219f,.45f,.34f,.32f,.043f,C(ink));
                    Line(.34f,.32f,.418f,.43f,.043f,C(ink));
                }
                else Line(.55f,.34f,.401f,.515f,.085f,C(baseColor));
            }
            else if(id.Contains("oculos"))
            {
                Box(.186f,.53f,.628f,.042f,ink);
                for(int j=0;j<2;j++)
                {
                    float x=.34f+j*.32f;
                    Disc(x,.48f,.19f,ink);Disc(x,.48f,.146f,0x3E5072);
                    Line(x-.04f,.458f,x+.026f,.581f,.019f,C(light));
                }
            }
            else if(id.Contains("relogio"))
            {
                Box(.392f,.09f,.216f,.82f,baseColor);
                for(int i=0;i<10;i++) Box(.392f,.125f+.082f*i,.216f,.01f,ink);
                Disc(.5f,.5f,.245f,baseColor);Disc(.5f,.5f,.207f,ink);
                Line(.5f,.5f,.443f,.596f,.019f,C(light));Line(.5f,.5f,.609f,.592f,.014f,C(light));
            }
            else if(id.Contains("bone"))
            {
                Disc(.437f,.5f,.283f,baseColor);
                Box(.2f,.21f,.58f,.293f,0xF2E9DF);
                Box(.224f,.421f,.61f,.088f,ink,0,.15f);
                Disc(.518f,.646f,.055f,light);
            }
            else
            {
                for(int j=0;j<28;j++)
                {
                    float a=2*Mathf.PI*j/28;
                    float x=.5f+.246f*Mathf.Cos(a),y=.5f+.34f*Mathf.Sin(a);
                    Disc(x,y,.056f,0xA96919); Disc(x,y,.039f,0xFFE37C);
                }
            }
        }

        void Vehicle()
        {
            // Preserve a car-like aspect even on full-width portrait buttons.
            float width=Mathf.Min(bounds.width,bounds.height*2.52f);
            bounds.x+=(bounds.width-width)*.5f;
            bounds.width=width;
            ratio=bounds.height/width;
            bool gt=motif==Motif.Car;
            int body=paint!=0?paint:gt?0xE32943:0x1580D4;
            int tire=0x141726;
            float roof=gt?.63f:.76f;
            Oval(.5f,.12f,.49f,.086f,RioUiAlpha(0x000000,.7f),Color.clear);
            RectBand(.032f,.195f,.937f,.235f,Color.Lerp(C(body),Color.black,.36f),C(body),.032f,.065f);
            Box(.05f,.39f,.875f,.088f,body,.054f,.174f);
            Box(.144f,.46f,.582f,roof-.46f,body,gt?.188f:.05f,.174f);
            Box(.181f,.48f,.5f,roof-.502f,0x142440,gt?.15f:.033f,.139f);
            Box(.397f,.469f,.019f,roof-.471f,body,.01f,-.01f);
            Line(.42f,roof-.039f,.506f,.491f,.025f,RioUiAlpha(0x81DBFF,.33f));
            Line(.34f,.313f,.338f,.47f,.005f,RioUiAlpha(0x000000,.38f));
            Line(.647f,.48f,.65f,.246f,.004f,RioUiAlpha(0x000000,.42f));
            Box(.368f,.387f,.047f,.012f,tire);
            Box(.03f,.17f,.94f,.054f,0x262936);
            Box(.036f,.335f,.058f,.044f,0xFF6D52);
            Box(.86f,.347f,.076f,.04f,0xE4FBFF,-.026f,.018f);
            Box(.891f,.236f,.063f,.043f,tire);
            Line(.055f,.32f,.92f,.33f,.009f,RioUiAlpha(0xFFFFFF,.41f));
            Line(.192f,.448f,.787f,.448f,.014f,RioUiAlpha(0xFFFFFF,.53f));
            foreach(float x in new[] {.212f,.759f})
            {
                float rad=Mathf.Min(.178f,.111f/ratio);
                Disc(x,.219f,rad*1.08f,0x0A0E19); Disc(x,.219f,rad,tire);
                Disc(x,.219f,rad*.72f,0xC2C8D1); Disc(x,.219f,rad*.64f,0x353B47);
                for(int i=0;i<9;i++)
                {
                    float a=i*2*Mathf.PI/9;
                    Line(x,.219f,x+Mathf.Cos(a)*rad*ratio*.69f,.219f+Mathf.Sin(a)*rad*.69f,.013f,C(0xDBDEE5));
                }
                Disc(x,.219f,rad*.16f,0xD5DFEF);
            }
        }
    }
}
