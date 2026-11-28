using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>
/// The player's money has one name in every text: Wallet (text-names-3, sweep 2 finding 15). The Home
/// screen said Balance, the House screen said Credits, the ledger said Wallet. "Balance" stays only
/// on the traveller's own account papers (their money, not the player's).
/// </summary>
public class WalletNameTests
{
    /// <summary>The two keys that print a traveller's account balance, not the player's wallet.</summary>
    private static readonly string[] TravellerBalanceKeys = { "account.row.balance", "doc.balance" };

    /// <summary>The project root: the working folder (Unity) or three folders above this file (the offline runner).</summary>
    private static string Root([CallerFilePath] string here = "") =>
        Directory.Exists("Assets/Scripts") ? Path.GetFullPath(".") : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", ".."));

    [Test]
    public void EnglishStrings_NeverNameTheWalletBalanceOrCredits()
    {
        string table = File.ReadAllText(Path.Combine(Root(), "Assets/Data/World/Culture/Strings_en.asset"));
        var pairs = Regex.Matches(table, @"- key: (\S+)\r?\n\s+text: (.+)");
        Assert.Greater(pairs.Count, 100, "the table is read");
        foreach (Match pair in pairs)
        {
            string key = pair.Groups[1].Value, text = pair.Groups[2].Value;
            if (!TravellerBalanceKeys.Contains(key))
                Assert.IsFalse(Regex.IsMatch(text, @"\bBalance\b"), key + " names the wallet Balance: " + text);
            if (key != "wallet.credits")
                Assert.IsFalse(Regex.IsMatch(text, @"\bCredits\s*[:\{]"), key + " names the wallet Credits: " + text);
        }
    }

    [Test]
    public void HomeScreens_LabelTheWalletWithTheWord()
    {
        string code = File.ReadAllText(Path.Combine(Root(), "Assets/Scripts/UI/HomeUIController.cs"));
        StringAssert.Contains("$\"Wallet: {world.money}", code);
        StringAssert.DoesNotContain("WalletForm.Label)}:", code);
    }
}
