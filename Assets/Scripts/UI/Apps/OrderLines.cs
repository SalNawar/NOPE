using System;
using System.Collections.Generic;

/// <summary>
/// The Orders app's words (the portals spec v3 OR3, OR9): the wallet line, a
/// node's state line (its price or "not enough", "Needs: …", in transit,
/// delivered or owned, and for an owned scanner where it stands), the
/// requisition form's Requires box, a band's name and an amount in the
/// wallet's currency, each from the UI strings (UiText). OrdersWindow writes
/// them only when what they show changes.
/// </summary>
public static class OrderLines
{
    /// <summary>Each branch's name key ("app.orders.branch.desk"), by the branch's number, made once.</summary>
    private static readonly string[] BranchKeys = MakeBranchKeys();

    /// <summary>The wallet line over the tree; on a day orders are closed (Orders.CanOrder, BUG-28d) it says so in place of the "paid now" sentence.</summary>
    public static string Wallet(WorldState world, ContentLibrarySO lib) =>
        UiText.Pc.Format(Closed(world, lib) ? "app.orders.walletClosed" : "app.orders.wallet", Money(world.money));

    /// <summary>True on a day orders are closed (the last day: an order would be charged and never arrive).</summary>
    public static bool Closed(WorldState world, ContentLibrarySO lib) => !Orders.CanOrder(world.day, lib != null ? lib.LastDay : 0);

    /// <summary>A branch's name (a band's head and the form's section).</summary>
    public static string Branch(UpgradeBranch branch) => UiText.Pc.Get(BranchKeys[(int)branch]);

    /// <summary>A node's state line: its price (or "not enough"), "Needs: …", "In transit · arrives day N", "Delivered day N" or "Owned"; for an owned scanner where it stands (on the node alone, where room is short; after the delivery day on the <paramref name="full"/> detail card). On a day orders are closed a tile that could be ordered says so instead of its price (BUG-28d).</summary>
    public static string State(WorldState world, ContentLibrarySO lib, UpgradeSO upgrade, OrderState state, bool full)
    {
        switch (state)
        {
            case OrderState.Locked:
                return UiText.Pc.Format("app.orders.needs", string.Join(", ", UpgradeTree.Missing(upgrade.Node, world.HasUpgrade).ConvertAll(id => NameOf(lib, id))));
            case OrderState.TooDear:
                return UiText.Pc.Format("app.orders.tooDear", OrderBook.Price(world, lib, upgrade), UiText.Pc.Currency(UiText.WalletForm.Short));
            case OrderState.InTransit:
                return UiText.Pc.Format("app.orders.inTransit", Orders.ArrivalDay(Orders.Pending(world.orders, upgrade.id)));
            case OrderState.Owned:
                OrderEntry delivery = Orders.Delivery(world.orders, upgrade.id);
                string owned = delivery != null ? UiText.Pc.Format("app.orders.delivered", delivery.deliveredDay) : UiText.Pc.Get("app.orders.owned");
                string install = Install(OrderBook.InstallStateOf(world, lib, upgrade));
                string service = full ? Service(world, lib, upgrade) : null;
                if (service != null)
                    owned += " · " + service;
                return install == null ? owned : full ? owned + " · " + install : install;
            case OrderState.Orderable when Closed(world, lib):
                return UiText.Pc.Get("app.orders.closed");
            default:
                return Money(OrderBook.Price(world, lib, upgrade));
        }
    }

    /// <summary>The form's Requires box: every prerequisite by name ("(owned)" after one owned), "None" for a root.</summary>
    public static string Requires(WorldState world, ContentLibrarySO lib, UpgradeSO upgrade)
    {
        var names = new List<string>();
        foreach (string id in upgrade.requires ?? Array.Empty<string>())
            names.Add(NameOf(lib, id) + (world.HasUpgrade(id) ? " (" + UiText.Pc.Get("app.orders.owned") + ")" : string.Empty));
        return names.Count > 0 ? string.Join(", ", names) : UiText.Pc.Get("app.orders.none");
    }

    /// <summary>An amount in the wallet's currency ("200 cr").</summary>
    public static string Money(int amount) => UiText.Pc.Format("app.orders.price", amount, UiText.Pc.Currency(UiText.WalletForm.Short));

    /// <summary>A portal repair's note on its detail card: its paid service booked ("Serviced, out tomorrow"), else its wear; null for any other node.</summary>
    private static string Service(WorldState world, ContentLibrarySO lib, UpgradeSO upgrade)
    {
        PortalSpec portal = OrderBook.PortalOf(lib, upgrade);
        if (portal == null)
            return null;
        if (OrderBook.ServiceBooked(world, portal.number))
            return UiText.Pc.Get("app.orders.serviceBooked");
        return UiText.Pc.Format("app.orders.wear", world.GetCounter(PortalWear.Key(portal.number)));
    }

    /// <summary>An owned scanner's place: Installed, In storage, Installs tomorrow, Swapped out tomorrow; null without a slot.</summary>
    private static string Install(InstallState state) =>
        state switch
        {
            InstallState.Installed => UiText.Pc.Get("app.orders.installed"),
            InstallState.Stored => UiText.Pc.Get("app.orders.stored"),
            InstallState.InstallsTomorrow => UiText.Pc.Get("app.orders.installsTomorrow"),
            InstallState.LeavesTomorrow => UiText.Pc.Get("app.orders.leavesTomorrow"),
            _ => null
        };

    /// <summary>An upgrade's name by its id (the id when the library lacks it).</summary>
    private static string NameOf(ContentLibrarySO lib, string id)
    {
        UpgradeSO upgrade = lib != null ? lib.GetUpgradeById(id) : null;
        return upgrade != null ? upgrade.displayName : id;
    }

    /// <summary>The branch name keys, by the branch's number (the enum is append-only, so the numbers stay).</summary>
    private static string[] MakeBranchKeys()
    {
        var branches = (UpgradeBranch[])Enum.GetValues(typeof(UpgradeBranch));
        int count = 0;
        foreach (UpgradeBranch b in branches)
            count = Math.Max(count, (int)b + 1);
        var keys = new string[count];
        foreach (UpgradeBranch b in branches)
            keys[(int)b] = "app.orders.branch." + ArtSlots.Key(b.ToString());
        return keys;
    }
}
