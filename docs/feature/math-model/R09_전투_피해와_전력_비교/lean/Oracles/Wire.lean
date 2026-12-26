import CombatPower.Damage
import CombatPower.Kill
import CombatPower.Power
import Conformance.Oracle

namespace CombatPower.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (separator : String) (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else separator.intercalate (items.map item)

def parseList {α : Type} (separator : String) (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn separator).mapM item

/-- Only for numbers that are not negative. -/
def showFraction (q : Rat) : String := s!"{q.num}/{q.den}"

def parseFraction (s : String) : Option Rat :=
  match s.splitOn "/" with
  | [numerator, denominator] => do
    let numerator ← parseNatArg numerator
    let denominator ← parseNatArg denominator
    if denominator = 0 then none else some (mkRat numerator denominator)
  | _ => none

def layers : List (String × Layer) := [("ground", .ground), ("air", .air), ("both", .both)]

def reaches : List (String × Reach) := [("ground", .ground), ("air", .air), ("any", .any)]

def showLayer : Layer → String
  | .ground => "ground"
  | .air => "air"
  | .both => "both"

def showReach : Reach → String
  | .ground => "ground"
  | .air => "air"
  | .any => "any"

def attributes : List (String × Attribute) :=
  [("light", .light), ("armored", .armored), ("biological", .biological), ("mechanical", .mechanical),
    ("robotic", .robotic), ("psionic", .psionic), ("massive", .massive), ("structure", .structure),
    ("hover", .hover), ("heroic", .heroic), ("summoned", .summoned)]

def showAttribute (a : Attribute) : String := ((attributes.find? fun entry => entry.2 = a).map (·.1)).getD ""

def valueIn {α : Type} (names : List (String × α)) (s : String) : Option α :=
  (names.find? fun entry => entry.1 == s).map (·.2)

def showBonus (b : Bonus) : String := s!"{showAttribute b.against}:{b.damage}:{b.perLevel}"

def parseBonus (s : String) : Option Bonus :=
  match s.splitOn ":" with
  | [against, damage, perLevel] => do
    return ⟨← valueIn attributes against, ← parseNatArg damage, ← parseNatArg perLevel⟩
  | _ => none

def showWeapon (w : Weapon) : String :=
  s!"{showReach w.reach} {w.damage} {w.perLevel} {w.attacks} {showFraction w.interval} {showList "," showBonus w.bonuses}"

def parseWeapon (s : String) : Option Weapon :=
  match s.splitOn " " with
  | [reach, damage, perLevel, attacks, interval, bonuses] => do
    let reach ← valueIn reaches reach
    let damage ← parseNatArg damage
    let perLevel ← parseNatArg perLevel
    let attacks ← parseNatArg attacks
    let interval ← parseFraction interval
    let bonuses ← parseList "," parseBonus bonuses
    if valid : 0 < attacks ∧ 0 < interval then
      some ⟨reach, damage, perLevel, attacks, interval, bonuses, valid.1, valid.2⟩
    else none
  | _ => none

def showBody (b : Body) : String :=
  s!"{showLayer b.layer} {showList "," showAttribute b.attributes} {b.armor} {b.armorLevel} {b.shieldLevel} {showFraction b.life} {showFraction b.shield}"

def parseBody (s : String) : Option Body :=
  match s.splitOn " " with
  | [layer, attributeNames, armor, armorLevel, shieldLevel, life, shield] => do
    let layer ← valueIn layers layer
    let attributeValues ← parseList "," (valueIn attributes) attributeNames
    let armor ← parseNatArg armor
    let armorLevel ← parseNatArg armorLevel
    let shieldLevel ← parseNatArg shieldLevel
    let life ← parseFraction life
    let shield ← parseFraction shield
    if valid : 0 < life ∧ 0 ≤ shield then
      some ⟨layer, attributeValues, armor, armorLevel, shieldLevel, life, shield, valid.1, valid.2⟩
    else none
  | _ => none

def showAttack (a : Attack) : String := s!"{showWeapon a.weapon}|{a.level}|{showBody a.target}"

def parseAttack (s : String) : Option Attack :=
  match s.splitOn "|" with
  | [weapon, level, target] => do return ⟨← parseWeapon weapon, ← parseNatArg level, ← parseBody target⟩
  | _ => none

def showLoss (l : Loss) : String := s!"{showFraction l.shield} {showFraction l.life}"

def parseLoss (s : String) : Option Loss :=
  match s.splitOn " " with
  | [shield, life] => do return ⟨← parseFraction shield, ← parseFraction life⟩
  | _ => none

def showKill : Option Kill → String
  | none => "none"
  | some k => s!"{k.attacks} {showFraction k.loops}"

def parseKill (s : String) : Option (Option Kill) :=
  if s == "none" then some none
  else
    match s.splitOn " " with
    | [attacks, loops] => do return some ⟨← parseNatArg attacks, ← parseFraction loops⟩
    | _ => none

def showFighter (f : Fighter) : String := s!"{showList "+" showWeapon f.weapons}|{f.level}|{showBody f.body}"

def parseFighter (s : String) : Option Fighter :=
  match s.splitOn "|" with
  | [weapons, level, body] => do
    return ⟨← parseList "+" parseWeapon weapons, ← parseNatArg level, ← parseBody body⟩
  | _ => none

def showBattle (b : Battle) : String := s!"{showList ";" showFighter b.ours}#{showList ";" showFighter b.enemies}"

def parseBattle (s : String) : Option Battle :=
  match s.splitOn "#" with
  | [ours, enemies] => do return ⟨← parseList ";" parseFighter ours, ← parseList ";" parseFighter enemies⟩
  | _ => none

def showTime (time : Option Rat) : String := (time.map showFraction).getD "none"

def parseTime (s : String) : Option (Option Rat) := if s == "none" then some none else (parseFraction s).map some

def showForecast (f : Forecast) : String := s!"{showTime f.ours} {showTime f.enemies}"

def parseForecast (s : String) : Option Forecast :=
  match s.splitOn " " with
  | [ours, enemies] => do return ⟨← parseTime ours, ← parseTime enemies⟩
  | _ => none

def lossCodec : Codec Attack Loss := ⟨showAttack, parseAttack, parseLoss⟩

def killCodec : Codec Attack (Option Kill) := ⟨showAttack, parseAttack, parseKill⟩

def forecastCodec : Codec Battle Forecast := ⟨showBattle, parseBattle, parseForecast⟩

end CombatPower.Wire
