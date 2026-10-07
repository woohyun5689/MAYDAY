using System;
using UnityEngine;

namespace Mayday
{
    public partial class MaydaySession
    {
        void ScatterNewJourneyLoot()
        {
            if(!IsHost)return;
            int seed=Guid.NewGuid().GetHashCode()&int.MaxValue;if(seed==0)seed=1;
            var layout=Resources.Load<MaydayLootLayout>(MaydayLootLayout.ResourcePath);
            try {MaydayLootDistribution.Scatter(State,layout,seed);}
            catch(Exception e){Debug.LogError("MAYDAY loot placement: "+e.Message);}
        }
    }
}
