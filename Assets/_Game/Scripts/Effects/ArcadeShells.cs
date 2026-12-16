#if UNITY_EDITOR
using UnityEngine;

namespace RealityStrike.Effects
{
    // Decorative meshes only. Alpha selects the finish in StudioShell.
    static class ArcadeShells
    {
        static readonly Color32 Black = new(31,32,35,64);
        static readonly Color32 Dark = new(51,53,57,64);
        static readonly Color32 Steel = new(83,85,90,64);
        static readonly Color32 Sand = new(192,163,119,64);
        static readonly Color32 Earth = new(145,119,83,64);
        static readonly Color32 Walnut = new(132,75,49,128);

        internal static void Build(int style,Transform root,out Transform shell,out Transform trim,out Transform flash)
        {
            bool wood = style == 2, tan = style == 1;
            string id = wood ? "Comet" : tan ? "Striker" : "Sunbeam";
            var body = new ShellMesh();
            var detail = new ShellMesh();
            Color32 paint = tan ? Sand : Steel, rear = wood ? Walnut : tan ? Earth : Dark;
            void P(Color32 c,float z,float y,float length,float height,float width,float angle=0,float x=0)
                => detail.Panel(c,new Vector3(x,y,z),new Vector3(width,height,length),.003f,new Vector3(angle,0,0));

            body.Ring(Dark,0,.012f,.22f,.72f);
            body.Ring(Black,0,.017f,.671f,.73f);
            for(int i=0;i<3;i++) body.Ring(Steel,0,.0178f,.676f+i*.009f,.680f+i*.009f);
            body.Loft(paint,(-.06f,.035f,-.036f,.025f),(-.033f,.047f,-.047f,.033f),
                (.22f,.047f,-.047f,.033f),(.246f,.034f,-.032f,.029f));
            body.Loft(tan?Earth:Dark,(.077f,-.025f,-.052f,.028f),(.103f,-.025f,-.086f,.032f),
                (.211f,-.025f,-.076f,.032f),(.222f,-.025f,-.042f,.03f));
            body.Loft(rear,(-.38f,.017f,-.142f,.024f),(-.35f,.028f,-.135f,.028f),
                (-.21f,wood?.016f:.031f,wood?-.06f:-.072f,.027f),(-.14f,.015f,-.039f,.024f),
                (-.055f,.023f,-.028f,.021f));
            P(Black,-.386f,-.061f,.018f,.162f,.053f);
            if(!wood)
            {
                P(tan?Sand:Steel,-.244f,.012f,.219f,.043f,.059f);
                P(Black,-.081f,0,.018f,.077f,.062f);
                P(Dark,-.313f,-.062f,.062f,.012f,.057f,-18);
            }
            P(rear,-.042f,-.107f,.057f,.154f,.044f,20);
            for(int i=0;i<9;i++) P(wood?Walnut:Black,-.029f-i*.004f,-.074f-i*.011f,.05f,.004f,.046f,20);
            P(Black,.049f,-.087f,.107f,.009f,.017f);
            P(Black,.043f,-.062f,.009f,.044f,.012f,15);

            float radius = wood ? .256f : .61f;
            float arc = wood ? 44 : 15;
            var pivot = new Vector3(0,-.055f,.153f+radius);
            body.Arch(wood?Dark:Steel,pivot,radius-.044f,radius+.044f,.045f,180,arc,.004f);
            for(int i=-1;i<=1;i++)
            {
                float r = radius+i*.021f;
                detail.Arch(Black,pivot,r-.004f,r+.004f,.047f,188- (wood?0:4),arc-(wood?11:6),.001f);
            }
            detail.Arch(Black,pivot,radius-.047f,radius+.047f,.049f,180+arc-2,2,.002f);
            if(wood)
            {
                body.Loft(Walnut,(.235f,.026f,-.027f,.027f),(.26f,.036f,-.04f,.032f),
                    (.399f,.032f,-.03f,.029f),(.432f,.025f,-.025f,.024f));
                P(Dark,.348f,.005f,.217f,.008f,.065f);
                P(Black,.434f,0,.016f,.065f,.059f);
                P(Steel,.474f,.024f,.091f,.018f,.021f);
                P(Dark,.52f,.014f,.019f,.048f,.028f,-26);
                P(Dark,.164f,.054f,.102f,.019f,.034f);
                P(Black,.129f,.067f,.026f,.014f,.037f);
            }
            else
            {
                float end = tan ? .443f : .526f;
                body.Loft(tan?Sand:Dark,(.208f,.047f,-.033f,.032f),(end,.047f,-.033f,.032f));
                P(Black,(end-.042f)/2,.05f,end+.042f,.01f,.033f);
                for(float z=-.035f;z<end;z+=.014f) P(Dark,z,.059f,.009f,.009f,.041f);
                for(float z=.252f;z<end-.012f;z+=.027f) P(Black,z,.025f,.019f,.009f,.065f);
                for(float z=.26f;z<end;z+=.014f) P(Dark,z,-.012f,.009f,.03f,.076f);
                P(Black,.002f,.07f,.079f,.017f,.045f);
                for(int s=-1;s<=1;s+=2) P(Dark,.008f,.088f,.025f,.036f,.009f,0,s*.017f);
                P(Steel,.008f,.106f,.023f,.006f,.039f);
            }
            float tip=wood?.621f:tan?.491f:.55f;
            P(Dark,tip,.019f,.028f,.063f,.027f);
            P(Black,tip+.006f,.063f,.013f,wood?.046f:.081f,.016f,8);
            if(!wood) P(Dark,tip-.016f,.066f,.011f,.071f,.015f,28);
            P(Black,.054f,.022f,.151f,.013f,.067f);
            P(Dark,.028f,.021f,.073f,.009f,.073f);
            P(tan?Earth:Dark,.094f,-.021f,.279f,.006f,.067f);
            foreach(float z in new[]{-.02f,.013f,.092f,.184f,.215f})
            {
                P(Black,z,-.008f,.012f,.012f,.069f);
                P(Steel,z,-.008f,.007f,.007f,.071f);
            }
            shell=body.Bake(root,id+"Shell");
            trim=detail.Bake(shell,id+(style==0?"Rotor":"Coil"));
            var light=new ShellMesh();
            light.Ring(new Color32(255,232,175,255),0,.027f,0,.073f,.012f);
            light.Sectors(5,new Color32(255,151,51,255),.021f,.063f,.005f,.027f,0,12);
            flash=light.Bake(shell,id+(style==0?"Pulse":"Flash"));
            flash.localPosition=Vector3.forward*.73f;
            flash.gameObject.SetActive(false);
        }
    }
}
#endif
