using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public partial struct CharacterPreset
    {
        public const int Slots=(int)Slot.Underwear+1;
        public static readonly List<GarmentDef>[] Catalogue=Index();
        static List<GarmentDef>[] Index()
        {
            var index=new List<GarmentDef>[Slots];
            for(int i=0;i<Slots;i++)index[i]=new List<GarmentDef>();
            foreach(var def in Wardrobe.Items)index[(int)def.slot].Add(def);
            return index;
        }

    }

    sealed class CharacterHistory
    {
        const int Limit=64;
        readonly List<CharacterPreset> changes=new List<CharacterPreset>(Limit);
        int current;
        internal CharacterHistory(CharacterPreset initial){changes.Add(initial);}
        internal bool CanUndo=>current>0;
        internal bool CanRedo=>current+1<changes.Count;
        internal CharacterPreset Move(int step)=>changes[current=Mathf.Clamp(current+step,0,changes.Count-1)];
        internal void Push(CharacterPreset next)
        {
            if(CanRedo)changes.RemoveRange(current+1,changes.Count-current-1);
            if(changes.Count==Limit)changes.RemoveAt(0);
            changes.Add(next);current=changes.Count-1;
        }
    }
}
