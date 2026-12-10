using System.Collections.Generic;

namespace LastFrontier.Core
{
    public sealed class World
    {
        public int version = 8;          // 2: upgrades, daily prices, ledger upkeep; 3: works, compost; 4: menu, contract, critic; 5: meadow, woodpile; 6: chapters, events, catering, festival; 7: events list, animal care, compost item, coast; 8: homestead layout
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
        public Dictionary<string, int> upgrades = new Dictionary<string, int>();   // upgrade id -> tiers bought
        public Dictionary<string, int> prices = new Dictionary<string, int>();     // good -> today's price in % of list (missing = 100)
        public List<Work> works = new List<Work>();
        public int compost;             // up to v6: ready compost units; v7 moves them onto the bin (compost is an item now)
        public List<string> menu = new List<string> { "tomato_salad", "pancake", "steamed_fish" };   // dish ids customers may order
        public Contract contract;       // the merchant's offer or accepted contract, null = none
        public int criticDay;           // the day a food critic last came (one a day at most)
        public Event evt;               // up to v6: the one event; v7 moves it into events
        public List<Event> events = new List<Event>();   // warned or running events, at most Defs.MaxEvents
        public Dictionary<string, string> seated = new Dictionary<string, string>();   // live order id -> customer kind (ticket badges)
        public int eventDay;            // the day the last event ran (events keep a gap)
        public Catering catering;       // a catering order offered or accepted (chapter 4 on), null = none
        public int festivalDay;         // the day of the next Grand Culinary Festival, 0 = not invited yet
        public int festivalServed;      // dishes served at it so far
        public int festivalTarget = Defs.FestivalTarget;
        public List<Place> layout = new List<Place>();   // units moved off their default spot
        public bool layoutMode;         // the team is rearranging the homestead (the restaurant stays closed)
    }

    /// <summary>A unit moved off its default spot: its tile and quarter turn (Core/Layout.cs).</summary>
    // shortcut: homestead only, no scene field; add one (missing = homestead) when another scene gets layouts.
    public sealed class Place
    {
        public string unit = "";
        public int c;
        public int r;
        public int q;
    }

    /// <summary>A warned event: announced the day before, it runs for its whole day.</summary>
    public sealed class Event
    {
        public string kind = "";        // drought | shortage | breakdown | critic
        public string good = "";        // shortage: the good the shop runs out of; breakdown: the work; critic: the dish
        public int day;
        public int last;                // the last day it runs (0 = the same day, as v6 events)
        public bool fixedUp;            // breakdown: the machine was repaired
    }

    /// <summary>A catering order: plates of several dishes cooked through the pass by an end day, paid in one sum.</summary>
    public sealed class Catering
    {
        public List<Part> parts = new List<Part>();
        public int reward;
        public int due;
        public bool accepted;
        public int paid;                // paid so far plate by plate; the last plate brings the rest of the reward
    }

    public sealed class Part
    {
        public string dish = "";
        public int qty;
        public int done;
    }

    /// <summary>A merchant contract: deliver qty of a good at the contract board by the end of day due.</summary>
    public sealed class Contract
    {
        public string good = "";
        public int qty;
        public int done;
        public int reward;
        public int due;
        public bool accepted;
    }

    /// <summary>A production building or animal pen: input waiting, the unit in progress, finished units waiting.</summary>
    public sealed class Work
    {
        public string id = "";          // its WorkDef id
        public int input;
        public double progress;         // 0..1 of the current unit
        public int output;
        public int second;              // second ingredient waiting (the pickle crock's salt)
        public double water = 1;        // animals: drink over a day, rain or a chef fills it
        public int mess;                // animals: one per unit made, dirty at Defs.MessDirty
        public double health = 1;       // animals: 0..1, slow; works slower when low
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
        public double angryUntil;       // a beehive: the swarm is out until then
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
        public int upkeep;
        public int made;                // units the works finished
        public int rep;                 // reputation gained (or lost) that day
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
