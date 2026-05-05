using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;

class Program
{
    static void Main()
    {
        string npcPath = "npc.xml";
        string lootPath = "loot.xml";
        string outputPath = "item_droper_generated.xml";

        // =========================
        // 1. Map LOOT -> NPCs
        // =========================
        XDocument npcDoc = XDocument.Load(npcPath);

        var lootToNpcs = npcDoc.Descendants("NPC")
            .Where(x => x.Attribute("Item_Loot") != null)
            .GroupBy(x => (string)x.Attribute("Item_Loot"))
            .ToDictionary(
                g => g.Key,
                g => g.Select(n => (string)n.Attribute("id")).ToList()
            );

        // =========================
        // 2. Read loot.xml
        // =========================
        XDocument lootDoc = XDocument.Load(lootPath);

        // ITEM -> list of (NPC, rate)
        Dictionary<string, List<(string npcId, double rate)>> itemDrops = new();

        foreach (var loot in lootDoc.Descendants("LOOT"))
        {
            string lootId = (string)loot.Attribute("id");

            if (lootId == null || !lootToNpcs.ContainsKey(lootId))
                continue;

            var npcList = lootToNpcs[lootId];

            // ---- ITEMS diretos ----
            foreach (var item in loot.Elements("ITEM"))
            {
                string itemId = (string)item.Attribute("id");
                double rate = ParseRate(item.Attribute("rate")?.Value);

                AddDrop(itemDrops, itemId, npcList, rate);
            }

            // ---- SELECT (nested loot) ----
            foreach (var select in loot.Elements("SELECT"))
            {
                double selectRate = ParseRate(select.Attribute("rate")?.Value);

                foreach (var item in select.Elements("ITEM"))
                {
                    string itemId = (string)item.Attribute("id");
                    double itemRate = ParseRate(item.Attribute("rate")?.Value);

                    double finalRate = (selectRate * itemRate) / 100.0;

                    AddDrop(itemDrops, itemId, npcList, finalRate);
                }
            }
        }

        // =========================
        // 3. Generate Final XML 
        // =========================
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        XNamespace xsd = "http://www.w3.org/2001/XMLSchema";

        XElement root = new XElement("maiet",
            new XAttribute(XNamespace.Xmlns + "xsi", xsi),
            new XAttribute(XNamespace.Xmlns + "xsd", xsd)
        );

        foreach (var kv in itemDrops.OrderBy(x => x.Key))
        {
            XElement itemNode = new XElement("ITEM",
                new XAttribute("id", kv.Key)
            );

            foreach (var drop in kv.Value)
            {
                itemNode.Add(new XElement("NPC",
                    new XAttribute("id", drop.npcId),
                    new XAttribute("rate", drop.rate.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture))
                ));
            }

            root.Add(itemNode);
        }

        XDocument outputDoc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            root
        );

        outputDoc.Save(outputPath);

        Console.WriteLine("success on item_droper.xml generation!");
    }

    // =========================
    // Helpers
    // =========================

    static void AddDrop(Dictionary<string, List<(string npcId, double rate)>> dict,
                        string itemId,
                        List<string> npcList,
                        double rate)
    {
        if (string.IsNullOrEmpty(itemId) || rate <= 0)
            return;

        if (!dict.ContainsKey(itemId))
            dict[itemId] = new List<(string, double)>();

        foreach (var npc in npcList)
        {
            dict[itemId].Add((npc, rate));
        }
    }

    static double ParseRate(string value)
    {
        if (double.TryParse(value, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out double result))
            return result;

        return 0;
    }
}