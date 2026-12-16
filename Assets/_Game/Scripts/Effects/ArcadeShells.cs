#if UNITY_EDITOR
using UnityEngine;
using static RealityStrike.Effects.ShellMesh;

namespace RealityStrike.Effects
{
    // Stylized laser-tag shells. Each moving group gets a single baked mesh.
    static class ArcadeShells
    {
        static readonly Color32 Gold = new(245,184,75,0);
        static readonly Color32 Brass = new(158,83,36,0);
        static readonly Color32 Coral = new(230,52,38,0);
        static readonly Color32 Plum = new(57,34,65,0);
        static readonly Color32 Copper = new(235,105,56,0);
        static readonly Color32 Violet = new(195,99,255,255);

        internal static void Build(int style, Transform root, out Transform shell, out Transform wheel, out Transform flash)
        {
            bool solar = style == 1;
            string id = solar ? "Striker" : "Comet";
            var glow = solar ? Mint : Violet;
            var body = new ShellMesh();
            var trim = solar ? Gold : Coral;
            var shadow = solar ? Teal : Plum;
            void Box(Color32 color,float x,float y,float z,float w,float h,float d,float bevel = .006f,float tilt = 0)
                => body.Panel(color,new Vector3(x,y,z),new Vector3(w,h,d),bevel,new Vector3(tilt,0,0));

            // Stepped central housing, illuminated back panel and a suspended power core.
            Box(Ink,0,0,.142f,.155f,.164f,.36f,.021f);
            Box(shadow,0,.004f,.124f,.184f,.123f,.218f,.018f);
            Box(trim,0,-.012f,.005f,.181f,.149f,.057f,.015f);
            Box(Ink,0,-.004f,-.035f,.147f,.108f,.032f,.012f);
            Box(shadow,0,.003f,-.052f,.122f,.078f,.009f);
            for(int i=0;i<5;i++)
                Box(i==4?Ice:glow,(i-2)*.020f,0,-.058f,.012f,.032f+.004f*i,.008f,.002f);
            Box(Ink,0,-.127f,.04f,.09f,.178f,.086f,.014f,14);
            Box(shadow,0,-.186f,.024f,.094f,.052f,.093f,.006f,14);

            if (solar)
            {
                // A flat, angular sun canopy with twin rising fins.
                Box(Gold,0,.061f,.203f,.149f,.079f,.452f,.017f);
                Box(Brass,0,.093f,.201f,.109f,.033f,.376f);
                Box(Ink,0,.107f,.18f,.085f,.022f,.324f);
                for(int i=0;i<8;i++) Box(i<2?Mint:Teal,0,.122f,.046f+.034f*i,.072f,.012f,.021f,.003f);
                Box(Ink,0,-.065f,.259f,.134f,.084f,.201f,.016f);
                Box(Gold,0,-.128f,.216f,.101f,.119f,.113f,.013f,-10);
                Box(Teal,0,-.184f,.226f,.113f,.035f,.121f,.007f,-10);
                Box(Mint,0,-.153f,.219f,.106f,.012f,.114f,.002f,-10);
                foreach(int s in new[]{-1,1})
                {
                    Box(Gold,s*.085f,0,.115f,.03f,.121f,.159f,.009f);
                    Box(Ivory,s*.087f,.114f,.112f,.023f,.105f,.069f,.008f,25);
                    Box(Mint,s*.087f,.154f,.132f,.026f,.014f,.043f,.003f,25);
                    Box(Ink,s*.086f,.011f,.311f,.036f,.117f,.215f,.012f);
                    for(int i=0;i<5;i++) Box(i==0?Mint:Gold,s*.104f,.019f,.248f+i*.034f,.015f,.077f,.019f,.004f,18);
                    Box(Brass,s*.1f,-.014f,.11f,.009f,.042f,.119f);
                    Box(Mint,s*.105f,-.01f,.11f,.007f,.009f,.093f);
                }
                body.Ring(Ink,0,.067f,.365f,.584f);
                body.Ring(Mint,.054f,.07f,.449f,.531f);
                body.Ring(Gold,0,.082f,.546f,.613f,.009f);
            }
            else
            {
                // A curved comet tail, scalloped shroud and radiating violet arcs.
                body.Arch(Plum,new(0,-.051f,.47f),.204f,.317f,.106f,181,48,.012f);
                body.Arch(Coral,new(0,-.051f,.47f),.214f,.302f,.115f,185,39,.007f);
                body.Arch(Violet,new(0,-.051f,.47f),.241f,.256f,.119f,186,37,.003f);
                body.Ring(Plum,.046f,.104f,.02f,.249f,.014f);
                body.Sectors(3,Coral,.09f,.117f,.042f,.176f,90,100,.012f);
                body.Sectors(3,Violet,.101f,.113f,.051f,.191f,30,12);
                body.Ring(Copper,.071f,.109f,.198f,.222f);
                body.Ring(Ink,0,.072f,.226f,.588f,.008f);
                body.Ring(Violet,.069f,.078f,.26f,.418f);
                body.Sectors(3,Coral,.072f,.092f,.263f,.4f,90,87,.012f);
                body.Ring(Copper,.043f,.097f,.405f,.438f,.006f);
                body.Ring(Coral,0,.071f,.535f,.596f,.011f);
                foreach(int s in new[]{-1,1})
                {
                    Box(Copper,s*.078f,.103f,.202f,.029f,.062f,.163f,.006f,14);
                    Box(Violet,s*.078f,.128f,.198f,.036f,.012f,.134f,.003f,14);
                    for(int i=0;i<3;i++)
                        Box(Ivory,s*.115f,.015f,.078f+.026f*i,.015f,.055f,.012f,.003f,23);
                }
                Box(Plum,0,.111f,.094f,.078f,.048f,.104f);
                Box(Copper,0,.138f,.117f,.058f,.024f,.137f,.006f,-9);
                Box(Violet,0,.144f,.071f,.036f,.019f,.055f,.004f);
            }
            float tip = solar ? .618f : .602f;
            body.Ring(glow,0,.054f,tip-.012f,tip);
            shell = body.Bake(root,id+"Shell");
            var coil = new ShellMesh();
            coil.Sectors(solar?6:4,shadow,.068f,.094f,.458f,.526f,0,solar?42:63,.005f);
            coil.Sectors(solar?6:4,glow,.092f,.097f,.467f,.514f,0,solar?15:33);
            wheel = coil.Bake(shell,id+"Coil");
            var burst = new ShellMesh();
            burst.Sectors(solar?6:8,glow,.044f,solar?.143f:.183f,0,.036f,0,14);
            burst.Ring(Ice,0,.084f,-.015f,.071f,.019f);
            burst.Sectors(5,Ice,.087f,.155f,.018f,.026f,15,5);
            flash = burst.Bake(shell,id+"Flash");
            flash.localPosition = Vector3.forward * tip;
            flash.gameObject.SetActive(false);
        }
    }
}
#endif
