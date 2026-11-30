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
    public void TheTableShowsInAFiveByFourFrameAndClearsTheBed()
    {
        int[] t = HomeProps.TableBox;
        Assert.GreaterOrEqual(t[0], HomeProps.SafeX[0]);
        Assert.LessOrEqual(t[0] + t[2], HomeProps.SafeX[1]);
        Assert.IsFalse(HomeProps.Overlap(t, HomeProps.Bed), "the table covers the bed");
        foreach (string id in HouseUpgrades)
            Assert.IsFalse(HomeProps.Overlap(t, HomeProps.Bounds(id)), id + " stands on the table's render");
    }
}
