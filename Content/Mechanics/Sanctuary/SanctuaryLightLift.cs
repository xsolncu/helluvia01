using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuaryLightLift : ModPlayer
{
    private const float Speed=6f;
    // A downward velocity on its own can be cancelled by platform collision.
    // Move the feet just past a registered ledge, never through a solid or a closed gate.
    private void DropFromLedge()
    {
        float feet=Player.Bottom.Y;
        int row=(int)MathF.Round(feet/16f);
        if(Math.Abs(feet-row*16f)>1.5f)return;
        int left=(int)(Player.position.X/16f),right=(int)((Player.position.X+Player.width-.01f)/16f);
        bool supported=false;
        for(int i=left;i<=right;i++)
        {
            Tile t=Main.tile[i,row];
            if(!t.HasTile)continue;
            if(t.TileType==TileID.Platforms && SanctuaryDecorPlacements.Landings.ContainsKey(new Point(i,row)))
                supported=true;
            else if(Main.tileSolid[t.TileType])return;
        }
        if(!supported)return;
        Vector2 next=Player.position;
        next.Y=row*16+5-Player.height;
        if(Collision.SolidCollision(next,Player.width,Player.height,false))return;
        Player.position=next;
        Player.velocity.Y=Math.Max(Player.velocity.Y,2f);
    }

    public override void PreUpdateMovement()
    {
        if(!SanctuaryAccess.Active || Player.dead || Player.grappling[0]>=0)return;
        if(Player.controlDown && !Player.controlUp)DropFromLedge();
        foreach(Rectangle shaft in SanctuaryLayout.Shafts)
        {
            float x=Player.Center.X;
            if(x<shaft.Left*16+Player.width*.5f || x>shaft.Right*16-Player.width*.5f)continue;
            float feet=Player.Bottom.Y;
            if(feet<shaft.Top*16-48 || feet>shaft.Bottom*16+2)continue;
            Player.fallStart=(int)(Player.position.Y/16f);
            if(Player.controlUp && !Player.controlDown)
            {
                float remaining=feet-shaft.Top*16;
                if(remaining>0)Player.velocity.Y=-Math.Min(Speed,remaining);
            }
            else if(Player.controlDown && feet<shaft.Bottom*16)
                Player.velocity.Y=Math.Min(Speed,shaft.Bottom*16-feet);
            break;
        }
    }
}
