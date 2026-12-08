using System.Collections.Generic;

namespace LastFrontier.Core
{
    public sealed class World
    {
        public int version = 1;
        public string id = "";
        public int seed;
        public int rng;                 // Rng.State, so a reloaded save continues the same random sequence
        public double minutes = 360;
        public string weather = "sun";
        public double weatherUntil;
        public string forecast = "sun";
        public int coins = 120;
        public int reputation = 100;
        public int chapter = 1;
        public string scene = "homestead";
        public bool restaurantOpen;   // a new campaign starts closed: the team opens it at the sign
        public int cargoCap = 12;
        public List<string> unlocks = new List<string>();
        public List<string> discoveries = new List<string>();
        public List<Stock> stock = new List<Stock>();
        public List<Plot> plots = new List<Plot>();
        public List<Node> nodes = new List<Node>();
        public List<Feed> feed = new List<Feed>();
        public int feedSeq;
        public Ledger today = new Ledger();
        public List<Ledger> history = new List<Ledger>();
        public Dictionary<string, int> stats = new Dictionary<string, int>();
    }

    public sealed class Stock
    {
        public string loc = "";
        public string good = "";
        public List<Lot> lots = new List<Lot>();
    }

    public sealed class Lot
    {
        public int qty = 1;
        public double born;
        public int quality = 1;
        public bool rare;
    }

    public sealed class Plot
    {
        public string id = "";
        public string crop = "";
        public double planted;
        public double growth;
        public double water = 1;
        public double fertility = 1;
        public string lastFamily = "";
        public int yieldLeft;
        public int quality = 1;
    }

    public sealed class Node
    {
        public string id = "";
        public string kind = "";
        public string good = "";
        public int left;
        public double regrowAt;
        public bool rareNode;
        public double biteUntil;
        public double nextBite;
        public bool rareBite;
    }

    public sealed class Feed
    {
        public int seq;
        public string kind = "";
        public string who = "";
        public string a = "";
        public string b = "";
        public int n;
        public double at;
    }

    public sealed class Ledger
    {
        public int day;
        public int income;
        public int expense;
        public int served;
        public int lost;
        public int sold;
        public int harvested;
    }

    public sealed class Op
    {
        public string kind = "";
        public string a = "";
        public string b = "";
        public int n;
        public string who = "";
        public int seq;
    }
}
