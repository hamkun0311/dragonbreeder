// Run with unity command eval_file <absolute path> 30000 --format json.
// Synthetic objects only; no player service, assets, PlayerPrefs or transactions.
int checks = 0;
void Check(bool condition, string name) { checks++; if (!condition) throw new System.Exception(name); }
DragonBreeder.Backend.DragonBreederDragon Dragon(string grade, int level, string[] skills,
    params DragonBreeder.Backend.DragonBreederDragonSkillValue[] values) =>
    new DragonBreeder.Backend.DragonBreederDragon { instanceId=System.Guid.NewGuid().ToString(), speciesId="fire",
        grade=grade, level=level.ToString(), skillIds=skills, skillValues=values, investedGold="500" };
DragonBreeder.Backend.DragonBreederDragonSkillValue Value(string id, int percent, int level=0) =>
    new DragonBreeder.Backend.DragonBreederDragonSkillValue {id=id,basePercent=percent.ToString(),baseLevel=level};
long Effect(DragonBreeder.Backend.DragonBreederDragon dragon, string skill) => DragonBreeder.Lobby.DragonSkillValues.EffectivePercent(dragon,skill);
var random = UnityEngine.Random.state;
try {
    var main=Dragon("D",10,new[]{"fire"},Value("FIRE_BASIC",160));
    var material=Dragon("D",3,new[]{"FIRE_BASIC","ice"},Value("fire",210),Value("ice",145));
    var before=JsonUtility.ToJson(material);
    Check(Effect(main,"fire")==169,"legacy base level");
    Check(Effect(material,"fire")==212,"material current effect");
    DragonBreeder.Lobby.DragonSkillValues.FuseInto(main,material,2);
    Check(Effect(main,"fire")==212,"duplicate chooses higher current effect");
    Check(Effect(main,"ice")==147,"material-only skill retains effect");
    Check(main.level=="10"&&main.grade=="D"&&main.speciesId=="fire"&&main.investedGold=="500","main identity and growth retained");
    Check(JsonUtility.ToJson(material)==before,"material input is not mutated");
    main=JsonUtility.FromJson<DragonBreeder.Backend.DragonBreederDragon>(JsonUtility.ToJson(main));
    Check(Effect(main,"fire")==212&&Effect(main,"ice")==147,"reference level survives serialization");
    main.level="11";
    Check(Effect(main,"fire")==213&&Effect(main,"ice")==148,"growth adds exactly once after fusion");

    main=Dragon("D",14,new[]{"fire"});material=Dragon("D",1,new[]{"ice"});
    DragonBreeder.Lobby.DragonSkillValues.FuseInto(main,material,2);
    Check(Effect(main,"ice")==100&&Effect(main,"fire")==113,"low-level material is not boosted by main past growth");
    main.level="15";Check(Effect(main,"ice")==101,"low material resumes future growth");

    main=Dragon("B",20,new[]{"thunder","LIGHTNING_BASIC"},Value("thunder",160),Value("LIGHTNING_BASIC",180));
    material=Dragon("B",4,new[]{"lightning"},Value("lightning",110));
    Check(Effect(main,"lightning")==237,"aliases and duplicate records choose maximum");
    DragonBreeder.Lobby.DragonSkillValues.FuseInto(main,material,6);
    Check(main.skillIds.Length==1&&Effect(main,"lightning")==237,"canonical union stays unique and never lowers effect");

    var child=Dragon("B",1,System.Array.Empty<string>());
    DragonBreeder.Lobby.DragonSkillValues.BreedInto(child,main,material,6);
    Check(Effect(child,"lightning")==237&&child.skillValues.All(v=>v.baseLevel==1),"breeding retains Lv.1 inheritance after anchored fusion");
    child.level="2";Check(Effect(child,"lightning")==240,"breed growth uses child grade");

    var names=new[]{"fire","ice","thunder","gold","wind","water","earth","dark","silver","fog","time"};
    var grades=new[]{"D","C","B","A","S"};var caps=new[]{2,4,6,8,11};
    for(int rank=0;rank<5;rank++) for(int seed=0;seed<16;seed++) {
        UnityEngine.Random.InitState(seed);
        main=Dragon(grades[rank],3,names.Take(7).ToArray(),names.Take(7).Select(n=>Value(n,170)).ToArray());
        material=Dragon(grades[rank],5,names.Skip(4).ToArray(),names.Skip(4).Select(n=>Value(n,220)).ToArray());
        var union=DragonBreeder.Lobby.DragonSkillText.Skills(main).Concat(DragonBreeder.Lobby.DragonSkillText.Skills(material)).Distinct().ToArray();
        var expected=union.ToDictionary(id=>id,id=>DragonBreeder.Lobby.DragonSkillValues.InheritedPercent(id,main,material));
        DragonBreeder.Lobby.DragonSkillValues.FuseInto(main,material,caps[rank]);
        Check(main.skillIds.Length==caps[rank]&&main.skillIds.Distinct().Count()==caps[rank],"grade cap and unique selection");
        Check(main.skillValues.Length==caps[rank]&&main.skillValues.All(v=>main.skillIds.Contains(v.id)),"no unselected metadata");
        Check(main.skillIds.All(id=>Effect(main,id)==expected[id]),"every selected option inherits its own maximum");
    }
} finally { UnityEngine.Random.state=random; }
return new {passed=true,checks};
