using System;
using System.Collections.Generic;

namespace SaveSystem
{
    [Serializable]
    public class SaveHeader
    {
        public int SlotIndex; public TimeStamp SaveTime; public PlayTime PlayTime; public List<int> PartyTemplateIDs;
    }
}