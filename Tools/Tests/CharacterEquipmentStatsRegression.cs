int checks=0;
void Check(bool condition,string message){checks++;if(!condition)throw new System.Exception(message);}
DragonBreeder.Backend.DragonBreederEquipment Item(string id,params string[] values)=>new DragonBreeder.Backend.DragonBreederEquipment{instanceId=id,options=Enumerable.Range(0,values.Length/2).Select(i=>new DragonBreeder.Backend.DragonBreederEquipmentOption{id=values[i*2],value=values[i*2+1]}).ToArray()};
var weapon=Item("weapon","ATK_PERCENT","10");var gloves=Item("gloves","ATK_PERCENT","10","HP_PERCENT","20");
var gear=new[]{weapon,gloves};
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(100,true,gear)==120,"Two 10% effects add to 20%, not 21%");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(1000,false,gear)==1200,"HP uses only HP percentages");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(150,true,gear)==180,"Mastery-adjusted unequipped base");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(100,true,new[]{weapon})==110,"Removing gear removes its contribution");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(100,true,new[]{weapon,weapon})==110,"Duplicate instance cannot double-count");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(100,true,null)==100,"No equipment preserves base");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(null,true,gear)==null,"Missing base remains unknown");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(101,true,new[]{Item("a","ATK_PERCENT","0.5"),Item("b","ATK_PERCENT","0.5")})==102,"Fractional effects sum before final floor");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(100,true,new[]{Item("a","ATTACK_HASTE","99","HP_SHIELD_PERCENT","99","ATK_PERCENT","NaN","ATK_PERCENT","-10")})==100,"Unrelated or malformed effects do not inflate attack");
Check(DragonBreeder.Lobby.CharacterTrainingRules.EquippedValue(long.MaxValue,true,gear)==null,"Overflow remains unknown");
return new{passed=true,checks,playModeEntered=false,liveRequests=0};
