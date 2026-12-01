using System.Collections.Generic;
using NUnit.Framework;

/// <summary>The Home room's upgrade props: one for each house upgrade, none touching another prop, the bed, the sleep panel, the HUD or the TV.</summary>
public class HomePropsTests
{
    /// <summary>The 18 house upgrades of world_source.json home.upgrades.</summary>
    private static readonly string[] HouseUpgrades =
    {
        "house_rations_b", "house_veg_box", "house_hen_share", "house_draught_seals", "house_insulation", "house_floor_up",
        "house_corner_flat", "house_second_lock", "house_strongbox", "house_alarm", "house_air_filter", "house_water_purifier",
        "house_medicine_cabinet", "house_clinic", "house_plant", "house_radio", "house_better_bed", "house_photo",
    };

    [Test]
    public void EveryHouseUpgradeHasAProp()
    {
        CollectionAssert.AreEquivalent(HouseUpgrades, new List<string>(HomeProps.Ids));
    }

    [Test]
    public void NoPropTouchesAnotherProp()
    {
        for (int i = 0; i < HouseUpgrades.Length; i++)
            for (int j = i + 1; j < HouseUpgrades.Length; j++)
                Assert.IsFalse(HomeProps.Overlap(HomeProps.Bounds(HouseUpgrades[i]), HomeProps.Bounds(HouseUpgrades[j])), $"{HouseUpgrades[i]} overlaps {HouseUpgrades[j]}");
    }

    [Test]
    public void NoPropTouchesTheBedThePanelTheHudOrTheTv()
    {
        foreach (string id in HouseUpgrades)
            foreach (int[] box in HomeProps.KeepOut)
                Assert.IsFalse(HomeProps.Overlap(HomeProps.Bounds(id), box), $"{id} overlaps keep-out {string.Join(",", box)}");
    }

    [Test]
    public void TheBedClickBoxCoversTheVisibleBedInAFiveByFourFrame()
    {
        int[] bed = HomeProps.Bed;
        int[] whole = HomeProps.KeepOut[1];
        Assert.IsTrue(bed[0] >= whole[0] && bed[1] >= whole[1] && bed[0] + bed[2] <= whole[0] + whole[2] && bed[1] + bed[3] <= whole[1] + whole[3], "the click box is not inside the bed");
        Assert.GreaterOrEqual(bed[2] * 2, HomeProps.SafeX[1] - whole[0], "the click box covers less than half of the visible bed");
        Assert.GreaterOrEqual(bed[0], HomeProps.SafeX[0]);
        Assert.LessOrEqual(bed[0] + bed[2], HomeProps.SafeX[1]);
    }

    [Test]
    public void EveryPropShowsInAFiveByFourFrame()
    {
        foreach (string id in HouseUpgrades)
        {
            int[] b = HomeProps.Bounds(id);
            Assert.GreaterOrEqual(b[0], HomeProps.SafeX[0], id);
            Assert.LessOrEqual(b[0] + b[2], HomeProps.SafeX[1], id);
            Assert.LessOrEqual(b[1] + b[3], HomeProps.PlateH, id);
        }
    }

    [Test]
    public void EveryWallPropStandsOnTheShelfLine()
    {
        int walls = 0;
        foreach (string id in HouseUpgrades)
        {
            if (!HomeProps.OnShelf(id))
                continue;
            walls++;
            int[] b = HomeProps.Bounds(id);
            int[] ledge = HomeProps.Ledge(id);
            Assert.AreEqual(HomeProps.ShelfY, b[1] + b[3], $"{id} does not stand on the shelf line");
            Assert.AreEqual(b[1] + b[3], ledge[1], $"{id}: gap between base and ledge");
            Assert.LessOrEqual(ledge[0], b[0], id);
            Assert.GreaterOrEqual(ledge[0] + ledge[2], b[0] + b[2], id);
        }
        Assert.AreEqual(9, walls);
    }

    [Test]
    public void NoLedgeTouchesAnotherPropTheBedThePanelOrTheHudAndAllShowInAFiveByFourFrame()
    {
        foreach (string id in HouseUpgrades)
        {
            if (!HomeProps.OnShelf(id))
                continue;
            int[] ledge = HomeProps.Ledge(id);
            foreach (int[] box in HomeProps.KeepOut)
                Assert.IsFalse(HomeProps.Overlap(ledge, box), $"ledge of {id} overlaps keep-out {string.Join(",", box)}");
            foreach (string other in HouseUpgrades)
                Assert.IsFalse(HomeProps.Overlap(ledge, HomeProps.Bounds(other)), $"ledge of {id} overlaps {other}");
            Assert.GreaterOrEqual(ledge[0], HomeProps.SafeX[0], id);
            Assert.LessOrEqual(ledge[0] + ledge[2], HomeProps.SafeX[1], id);
        }
    }

    [Test]
    public void EveryPropHasAContactShadowCentredOnItsBase()
    {
        foreach (string id in HouseUpgrades)
        {
            int[] b = HomeProps.Bounds(id);
            int[] s = HomeProps.Shadow(id);
            Assert.Greater(s[2], 0, id);
            int centre = s[1] + s[3] / 2;
            Assert.LessOrEqual(System.Math.Abs(centre - (b[1] + b[3])), 4, $"{id}: shadow is not on the base");
            Assert.GreaterOrEqual(s[0], b[0] - b[2] / 10, id);
            Assert.LessOrEqual(s[0] + s[2], b[0] + b[2] + b[2] / 10, id);
        }
        Assert.AreEqual(0, HomeProps.Shadow("none")[2]);
        Assert.AreEqual(0, HomeProps.Ledge("house_veg_box")[2]);
    }
}
