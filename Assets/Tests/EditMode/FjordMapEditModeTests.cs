using AreArpg.Core;
using AshenCrypt.WorldForge.Core;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    public sealed class FjordMapEditModeTests
    {
        [Test]
        public void PublishedFjordMapLoadsFromResourcesWithItsPinnedHash()
        {
            var asset = Resources.Load<TextAsset>("ARE/RegionalMaps/" + BorderlandMaps.FjordAsset);
            Assert.IsNotNull(asset, "Die gebackene Rotwellen-Karte muss unter Resources liegen");
            var fjord = ForgedWorldMap.FromBytes(asset.bytes);
            Assert.AreEqual(BorderlandMaps.FjordHash, fjord.ContentHash);
            var road = ForgedWorldMap.FromBytes(Resources.Load<TextAsset>("ARE/RegionalMaps/" + RegionNetwork.Aschenstrasse).bytes);
            var mill = ForgedWorldMap.FromBytes(Resources.Load<TextAsset>("ARE/RegionalMaps/" + RegionNetwork.AlteMuehle).bytes);
            var maps = new BorderlandMaps(road, mill, fjord);
            Assert.IsTrue(maps.CanStandAct10(-42000, 133000));
            Assert.AreEqual(FjordPlace.Hall, maps.FjordPlaceAt(-42000, 114000));
            Assert.AreEqual(2400, fjord.HeightMm(-42000, 133000));
        }
    }
}
