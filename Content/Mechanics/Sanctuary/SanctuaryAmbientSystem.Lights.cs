using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed partial class SanctuaryAmbientSystem
{
    // World positions of wicks, not the centres of the parent furniture.
    // Close sets of candles share one halo and have individual emission points.
    private readonly record struct Fixture(float X,float Y,int Count=1,float Spacing=0f)
    {
        internal Vector2 Position=>At(X,Y);
    }
    private static readonly Fixture[] WarmLights={
        // Upper sanctum, including the two long votive tables
        new(424,178.4f),new(426.6f,178.3f,2,.6f),new(432.8f,178.5f,2,.6f),
        new(435.6f,178,3,.7f),new(438.5f,173.7f,3,1),new(445.4f,178.4f,4,.65f),
        new(455.8f,178.4f),new(459.9f,177.4f,4,.68f),new(466.9f,177.5f,5,.9f),
        new(472.9f,177.5f,5,.9f),new(479.7f,177.4f,4,.7f),new(483.6f,178.4f),
        new(493.6f,178.3f,4,.7f),new(500.5f,173.7f,3,1),new(503.2f,178.2f,3,.7f),
        new(506.2f,178.4f,2,.6f),new(511.9f,178.3f,2,.6f),new(514.5f,178.4f),
        // Western residence and library
        new(341.8f,201.6f,2,.46f),new(343.4f,202.5f,3,.55f),new(344.2f,201.3f,2,.4f),
        new(357.1f,202.5f,3,.5f),new(362,202,2,.5f),new(366.2f,199.4f,3,.4f),
        new(367.4f,197.2f,3,.7f),new(369,199.1f,3,.42f),new(371.3f,201.3f),
        new(386.6f,201.9f,3,.5f),new(390.8f,201.5f,2,.55f),new(393.6f,201.5f,2,.6f),
        new(399,197.1f),new(344.5f,216.1f),new(351.8f,216,3,.36f),new(360.8f,215.9f,2,.4f),
        new(369,216.1f),new(378.6f,215.1f,3,.55f),new(380.4f,212.4f),
        new(382.8f,209.6f),new(389.4f,209.6f),new(390.1f,215.2f,3,.6f),
        // Pool
        new(341.8f,226,3,.66f),new(389.1f,226,3,.66f),new(348.1f,231.3f,3,.55f),
        new(350.3f,230.3f,2,.6f),new(381.8f,229.9f,2,.5f),new(385,230.2f,2,.6f),
        new(386,231.3f,3,.55f),new(346.7f,236.2f,3,.5f),new(387.3f,236.2f,3,.5f),
        // Nave, shop and altar
        new(427.3f,198.3f,3,.9f),new(436.9f,201.8f),new(426.8f,215.2f),new(438,215.2f),
        new(495.8f,195.6f,3,1.35f),new(506,197,3,1.3f),new(464.9f,211.4f,2,.5f),
        new(475.2f,211.4f,2,.5f),new(463.6f,214.2f,3,.5f),new(476.3f,214.2f,3,.5f),
        // Barracks, armory, trials
        new(557.2f,199),new(565.8f,196.7f),new(568.8f,199),
        new(560.8f,204.2f,3,.54f),new(569.4f,205.6f),new(547.7f,212.9f),
        new(567.2f,216.7f,2,.45f),new(572,216.7f,2,.45f),new(597.2f,214.6f),
        new(550.8f,235.1f,2,.55f),new(555.8f,235.3f),new(557.6f,235.5f),
        new(559.5f,235.4f,2,.48f),new(580.6f,235.4f,2,.48f),new(582.8f,235.6f),
        new(584.8f,235.1f,2,.45f),new(597.4f,226.6f,3,.74f),
        // Corridor and entrance
        new(421.7f,233.8f,3,.9f),new(516.6f,233.8f,3,.9f),
        new(457,254.5f),new(482.6f,254.5f)
    };
    private static readonly Fixture[] ColdLights={
        new(422,177.1f),new(439.6f,177.3f),new(452.5f,177),new(463.3f,174.6f),
        new(476.6f,174.6f),new(486.8f,177),new(499.4f,177.3f),new(516.5f,177.1f),
        new(336.4f,203.5f),new(371.5f,202.6f),new(403.7f,202.8f),new(409.8f,201.2f),
        new(336.3f,216.1f),new(349.6f,216.2f),new(363.6f,216.1f),new(395.7f,216),new(409.8f,214),
        new(337.2f,232.7f),new(358.2f,229.8f),new(377.8f,229.8f),new(392.5f,232.7f),
        new(415.9f,201.6f),new(442.4f,203.5f),new(450.7f,206.7f),new(449.8f,213.2f),
        new(422.3f,216.7f),new(457.6f,212.5f),new(462,210.7f),new(478,210.7f),new(482,212.5f),
        new(489.8f,213.2f),new(488.9f,206.7f),new(493,203),new(509.6f,203.8f),new(514.2f,204.6f),
        new(501.6f,216.7f),new(507.6f,215.8f),new(509.5f,216),new(517.7f,215.8f),
        new(529.8f,204.5f),new(539.1f,204.5f),new(542.2f,205.2f),new(574.8f,203.8f),new(581.9f,203.8f),
        new(537.4f,215.4f),new(542.1f,216.3f),new(547.6f,215.7f),new(557.9f,215.8f),new(574.5f,216),new(581.4f,216),
        new(537.7f,234),new(542.1f,235),new(547.3f,233.6f),new(561.5f,235),new(578.6f,235),new(599,233.6f),
        new(414.6f,237.4f),new(425.5f,237.4f),new(434,237.4f),new(438.5f,237.4f),new(445.5f,237.4f),
        new(459.6f,237.4f),new(468.5f,237.4f),new(471.7f,237.4f),new(480.1f,237.4f),new(493.7f,237.4f),
        new(500.5f,237.4f),new(504.7f,237.4f),new(513,237.4f),new(523.5f,237.4f),
        new(453.2f,254.1f),new(465,253),new(475,253),new(485.9f,254.1f)
    };

    private static void DrawLights(SpriteBatch sb,Fixture[] group,bool warm,float t)
    {
        Color c=warm?Honey:Azure;
        foreach(var f in group)
        {
            Vector2 origin=f.Position;
            if(!Visible(origin))continue;
            float seed=Unit(f.X*.617f+f.Y*.231f)*6.28f;
            float near=Near(origin,125);
            float flicker=.8f+.12f*MathF.Sin(seed+t*4)+.08f*MathF.Sin(seed*2+t*9);
            Bloom(sb,origin,c,36+4*f.Count,(.21f+near*.23f)*flicker);
            for(int i=0;i<f.Count;i++)
            {
                float a=seed+i*2.39f;
                Vector2 wick=origin+new Vector2((i-(f.Count-1)*.5f)*f.Spacing*16,0);
                Bloom(sb,wick,c,13+2*MathF.Sin(a+t*7),.38f*flicker);
                int count=f.Count==1?4:2;
                for(int k=0;k<count;k++)
                {
                    float b=a+k*2.77f;
                    float u=Unit(t*(.4f+.093f*MathF.Sin(b))+k*.473f+a);
                    float dx=(3+u*7)*MathF.Sin(t*2+b)+near*PlayerWind()*u;
                    Vector2 q=wick+new Vector2(dx,-3-u*(26+11*MathF.Cos(b)));
                    Haze(sb,q,3.8f,4.6f,c,(.74f+.22f*near)*MathF.Sin(MathHelper.Pi*u));
                }
            }
        }
    }
    private static float Near(Vector2 p,float radius)
    {
        float a=Math.Clamp(1-Vector2.DistanceSquared(Main.LocalPlayer.Center,p)/(radius*radius),0,1);
        return a*a;
    }
    private static float PlayerWind()=>Math.Clamp(Main.LocalPlayer.velocity.X*1.6f,-14f,14f);
}
