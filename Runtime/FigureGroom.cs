using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // A new outfit may add or remove the cap, which changes the hair.
        void RefitHead()
        {
            if(!headByBody || !headSkin)return;
            bool hat=Kit.outfit.Has(Slot.Headwear);
            if(hat==headHat)return;
            headHat=hat;
            InstallHead(headData.spec,hat);
        }
    }
}
