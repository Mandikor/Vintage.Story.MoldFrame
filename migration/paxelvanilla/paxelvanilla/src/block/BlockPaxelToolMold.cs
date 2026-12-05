using Vintagestory.API.Config;
using Vintagestory.GameContent;

namespace paxelvanilla.src.block;

public class BlockPaxelToolMold : BlockToolMold
{
    public override string GetItemDescText() => Attributes?["breaksWhenFilled"].AsBool() == false
        ? "<br><br>" + Lang.Get("paxelvanilla:paxelmold-reusable-description")
        : base.GetItemDescText();
}
