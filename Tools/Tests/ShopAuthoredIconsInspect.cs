if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode required");
var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/Lobby_Scene.unity");
if (!scene.isLoaded) throw new System.Exception("Loaded lobby required");
var shop = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)).Single();
var registry = DragonBreeder.Lobby.MenuUiRegistry.For(shop);
if (registry?.root != shop.screen.transform) throw new System.Exception("Shop registry mismatch");
string SpriteId(Sprite sprite) => sprite == null ? "<none>" : AssetDatabase.GetAssetPath(sprite) + "#" + sprite.name;
var rows = shop.content.GetComponentsInChildren<DragonBreeder.Lobby.ShopProductCard>(true)
    .Select(c => new { id = c.name, authored = SpriteId(c.icon?.sprite), catalog = SpriteId(shop.catalog.products.FirstOrDefault(p => p.id == c.name)?.icon) }).ToArray();
var result = new { passed = true, scene = scene.path, scene.isDirty, rows, mismatches = rows.Count(r => r.authored != r.catalog) };
System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261112_AuthoredIcons");
System.IO.File.WriteAllText("Docs/ShopMenu/20261112_AuthoredIcons/inspection.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return new { passed = true, scene.isDirty, cards = rows.Length, result.mismatches };
