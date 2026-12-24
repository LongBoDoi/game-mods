using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using LevelEditorStub;
using OC2DIYLevel;
using UnityEngine;

/// <summary>
/// Shows each dish's own model inside the pot, basket, steamer, mixing bowl or blender it is made in, where the game knows only
/// a coloured liquid. The models come with the level (lvgen/inside.py): in the level's data they stand behind the utensil's
/// other models, named "inside/pot/MeatSO+OnionSO" after what is in it. Only for the eye: nothing is sent to the other players.
/// build_market.py --dll compiles it into the level set's folder, so whoever has the level has this too.
/// </summary>
[BepInPlugin("com.manhl.overcooked2.foodinside", "Food Inside", "1.0.1")]
[BepInDependency("dev.gua.overcooked.diylevel")]
public class FoodInside : BaseUnityPlugin
{
    private void Awake()
    {
        new Harmony("com.manhl.overcooked2.foodinside").Patch(AccessTools.Method(typeof(PseudoPrefabCookingUtensil), "Setup"),
            postfix: new HarmonyMethod(typeof(FoodInside), "AfterSetup"));
    }

    private static void AfterSetup(PseudoPrefabCookingUtensil __instance)
    {
        var stub = __instance.GetComponent<PseudoPrefabCookingUtensilStub>();
        if (stub == null || stub.models.Length <= stub.allowedIngredientSOs.Length) return;   // no level of ours
        if (stub.transform.localScale.x != 1f) Shrink(__instance.childGameObject, stub.transform.localScale.x);
        var view = __instance.childGameObject.AddComponent<UtensilView>();
        foreach (GameObject model in stub.models.Skip(stub.allowedIngredientSOs.Length))
            if (model != null) view.Models[model.name.Substring(model.name.LastIndexOf('/') + 1)] = model;
        view.Names = stub.allowedIngredientSOs.Select(f => f.name).ToArray();
        view.Foods = stub.allowedIngredientSOs.Select(f => RecipeHelper.GetOrderDefinitionNode(f)).ToArray();
    }

    /// <summary>A shorter skewer: the game's is 1.5 tiles long and lies on the next hob too. The game gives the utensil itself its full
    /// size back whenever someone puts it down, so its parts are scaled.</summary>
    private static void Shrink(GameObject skewer, float size)
    {
        foreach (Transform part in skewer.transform) part.localScale *= size;
        var food = skewer.GetComponent<CookableContainer>().m_cosmeticsPrefab.GetComponent<SkewerCosmeticDecisions>();   // the loader's copy for this skewer
        food.m_contentsOffset *= size;
        food.m_contentsBounds *= size;
    }
}

public class UtensilView : MonoBehaviour
{
    public readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
    public string[] Names;
    public OrderDefinitionNode[] Foods;
    private ClientIngredientContainer box;
    private ClientCookingHandler cook;
    private ClientMixingHandler mix;
    private GameObject liquid, meal, model, shown;   // the game's two ways to show food, our model's prefab and the model itself
    private bool changed, done, burnt;

    private void LateUpdate()   // after the game's own changes of this frame
    {
        if (box == null && !Find()) return;
        bool nowDone = cook != null && cook.GetCookedOrderState() != CookedCompositeOrderNode.CookingProgress.Raw;
        bool nowBurnt = cook != null && cook.GetCookedOrderState() == CookedCompositeOrderNode.CookingProgress.Burnt
            || mix != null && mix.GetMixedOrderState() == MixedCompositeOrderNode.MixingProgress.OverMixed;
        if (changed || nowDone != done || nowBurnt != burnt)
        {
            changed = false; done = nowDone; burnt = nowBurnt;
            Show();
        }
        if (shown == null) return;
        if (liquid != null && liquid.activeSelf) liquid.SetActive(false);
        if (Meal() != null && meal.activeSelf) meal.SetActive(false);
    }

    private bool Find()   // while the level loads the game adds these one kind after the other, on a slow computer some frames apart
    {
        cook = GetComponent<ClientCookingHandler>();
        mix = GetComponent<ClientMixingHandler>();
        if (cook == null && GetComponent<CookingHandler>() != null || mix == null && GetComponent<MixingHandler>() != null) return false;
        box = GetComponent<ClientIngredientContainer>();
        if (box == null) return false;
        var pot = GetComponentInChildren<ContentsCosmeticDecisions>(true);
        var blender = GetComponentInChildren<BlenderCosmeticDecisions>(true);
        liquid = pot != null ? pot.m_contentsObject : blender != null ? blender.m_contentsObject : null;
        box.RegisterContentsChangedCallback(c => changed = true);
        changed = true;
        return true;
    }

    private GameObject Meal()
    {
        if (meal == null)
        {
            var look = GetComponentInChildren<MealCosmeticDecisions>(true);
            Transform food = look != null ? look.transform.Find("IngredientContainer") : null;
            if (food != null) meal = food.gameObject;
        }
        return meal;
    }

    private void Show()
    {
        string what = Contents();
        GameObject want = null;
        if (!(done && Models.TryGetValue(what + " done", out want))) Models.TryGetValue(what, out want);
        if (want != model || burnt)
        {
            if (shown != null) Destroy(shown);
            shown = null; model = want;
            if (want != null)
            {
                shown = (GameObject)Instantiate(want, NetworkUtils.FindVisualRoot(gameObject), false);
                if (burnt) foreach (Renderer r in shown.GetComponentsInChildren<Renderer>()) r.material.color = new Color(0.16f, 0.13f, 0.12f);
            }
        }
        if (shown != null) return;
        if (liquid != null) liquid.SetActive(box.GetContentsCount() > 0);
        if (Meal() != null) meal.SetActive(true);
    }

    /// <summary>What is in it, as in the models' names: "MeatSO+OnionSO".</summary>
    private string Contents()
    {
        var names = new List<string>();
        foreach (AssembledDefinitionNode food in box.GetContents())
        {
            int i = Array.FindIndex(Foods, f => AssembledDefinitionNode.Matching(f, food));
            names.Add(i < 0 ? "?" : Names[i]);
        }
        names.Sort(string.CompareOrdinal);
        return string.Join("+", names.ToArray());
    }
}
