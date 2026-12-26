import CombatPower.Damage
import CombatPower.Power
import Conformance.Oracle

namespace CombatPower.Generate

open Conformance (nextSeed)

/-- The `index`-th number below `bound` drawn from `seed`. The low bits of the seed sequence repeat
quickly, so the high ones are used. -/
def draw (seed index bound : Nat) : Nat := (index + 1).repeat nextSeed seed / 2 ^ 32 % bound

/-- A seed for a part of the input, away from the sequence that `draw seed` runs through. The seeds of
successive inputs follow each other in that sequence, so each input starts from a branch too. -/
def branch (seed index : Nat) : Nat := nextSeed ((seed + (index + 1) * 11400714819323198485) % 2 ^ 64)

def allAttributes : List Attribute :=
  [.light, .armored, .biological, .mechanical, .robotic, .psionic, .massive, .structure, .hover, .heroic, .summoned]

def drawAttributes (seed size : Nat) : List Attribute :=
  (allAttributes.rotateLeft (draw seed 0 11)).take (draw seed 1 (min size 3 + 1))

/-- Half of the bonuses are against an attribute that the target has. -/
def drawBonuses (seed size : Nat) (attributes : List Attribute) : List Bonus :=
  (List.range (draw seed 0 (min size 2 + 1))).map fun k =>
    let part := branch seed k
    let known := attributes.getD k .light
    { against := if draw part 0 2 = 0 then known else allAttributes.getD (draw part 1 11) .light
      damage := draw part 2 31
      perLevel := draw part 3 4 }

/-- A Carrier strikes 16 times in one attack. -/
def drawAttacks (seed : Nat) : Nat :=
  match draw seed 0 8 with
  | 0 => 16
  | 1 => 5 + draw seed 1 11
  | _ => 1 + draw seed 1 4

theorem drawAttacks_pos (seed : Nat) : 0 < drawAttacks seed := by unfold drawAttacks; split <;> omega

/-- Weak weapons meet armor that is as strong as they are. -/
def drawWeapon (seed size : Nat) (reach : Reach) (attributes : List Attribute) : Weapon :=
  let weak := draw seed 0 3 = 0
  { reach
    damage := if weak then 1 + draw seed 1 4 else 4 + draw seed 1 80
    perLevel := draw seed 2 (if weak then 2 else 6)
    attacks := drawAttacks (branch seed 1)
    interval := ((50 + draw seed 4 950 : Nat) : Rat) / 16
    bonuses := drawBonuses (branch seed 0) size attributes
    attacks_pos := drawAttacks_pos _
    interval_pos := by
      rw [Rat.lt_div_iff (by grind), Rat.zero_mul]
      exact Rat.natCast_pos.mpr (by omega) }

def drawReach (seed index : Nat) : Reach :=
  match draw seed index 3 with
  | 0 => .ground
  | 1 => .air
  | _ => .any

def drawLayer (seed index : Nat) : Layer :=
  match draw seed index 5 with
  | 0 | 1 => .ground
  | 2 | 3 => .air
  | _ => .both

def quarters (n : Nat) : Rat := (n : Rat) / 4

def makeBody (layer : Layer) (attributes : List Attribute) (armor armorLevel shieldLevel : Nat) (life shield : Rat) : Body :=
  { layer, attributes, armor, armorLevel, shieldLevel
    life := if 0 < life then life else 1
    shield := if 0 ≤ shield then shield else 0
    life_pos := by split <;> grind
    shield_nonneg := by split <;> grind }

/-- A Larva has an armor of 10, and an Ultralisk an armor level of up to 5. -/
def drawBody (seed : Nat) (layer : Layer) (attributes : List Attribute) : Body :=
  makeBody layer attributes (if draw seed 6 8 = 0 then 10 else draw seed 0 6) (draw seed 1 6) (draw seed 2 4)
    (quarters (1 + draw seed 3 2200)) (if draw seed 4 2 = 0 then 0 else quarters (draw seed 5 1400))

def withLife (b : Body) (life : Rat) : Body :=
  makeBody b.layer b.attributes b.armor b.armorLevel b.shieldLevel life b.shield

/-- Life and shield close to a whole number of strikes, where one strike more or less decides. -/
def onEdge (seed : Nat) (w : Weapon) (level : Nat) (b : Body) : Body :=
  let s := strikeOn w level b
  let shield := match draw seed 0 4 with
    | 0 => 0
    | 1 => (draw seed 1 6 : Rat) * s.onShield
    | 2 => (draw seed 1 6 : Rat) * s.onShield + quarters (1 + draw seed 2 12)
    | _ => (1 + draw seed 1 5 : Rat) * s.onShield - quarters (1 + draw seed 2 12)
  let life := (1 + draw seed 3 (3 * w.attacks) : Rat) * s.onLife
  let edged := makeBody b.layer b.attributes b.armor b.armorLevel b.shieldLevel life shield
  let spill := (Attack.mk w level edged).spill
  match draw seed 4 5 with
  | 0 => edged
  | 1 => withLife edged (life + 1 / 4)
  | 2 => withLife edged (life - 1 / 4)
  | 3 => withLife edged (life + spill)
  | _ => withLife edged (life + spill + 1 / 4)

def genAttack (seed size : Nat) : Attack :=
  let seed := branch seed 0
  let attributes := drawAttributes (branch seed 1) size
  let weapon := drawWeapon (branch seed 2) size (drawReach seed 0) attributes
  let level := draw seed 1 4
  let body := drawBody (branch seed 3) (drawLayer seed 2) attributes
  ⟨weapon, level, if draw seed 3 3 = 0 then body else onEdge (branch seed 4) weapon level body⟩

/-- Two weapons are one against each layer, in either order. Some pairs strike equally hard. -/
def drawWeapons (seed size : Nat) (attributes : List Attribute) : List Weapon :=
  let first := drawWeapon (branch seed 0) size .ground attributes
  let second := drawWeapon (branch seed 1) size .air attributes
  let second := if draw seed 1 3 = 0 then
      { second with damage := first.damage, perLevel := first.perLevel, bonuses := first.bonuses }
    else second
  match draw seed 0 8 with
  | 0 => []
  | 1 | 2 => [drawWeapon (branch seed 0) size .any attributes]
  | 3 => [first]
  | 4 => [second]
  | 5 | 6 => [first, second]
  | _ => [second, first]

/-- `theme` is the side's own layer: 0 for ground only, 1 for air only, otherwise any. -/
def drawFighter (seed size theme : Nat) (against : List Attribute) : Fighter :=
  let layer := match theme with
    | 0 => .ground
    | 1 => .air
    | _ => drawLayer seed 0
  { weapons := drawWeapons (branch seed 0) size against
    level := draw seed 1 4
    body := drawBody (branch seed 2) layer (if draw seed 2 2 = 0 then against else drawAttributes (branch seed 1) size) }

/-- A third of the units are of the same kind as the first one, and half of those have its life too. -/
def drawMember (seed size theme : Nat) (against : List Attribute) (k : Nat) : Fighter :=
  let own := branch seed k
  let first := drawFighter (branch seed 0) size theme against
  match draw own 7 6 with
  | 0 => first
  | 1 => { first with body := withLife first.body (quarters (1 + draw own 8 2200)) }
  | _ => drawFighter own size theme against

def drawSide (seed size : Nat) (against : List Attribute) : List Fighter :=
  let theme := draw seed 0 5
  let count := if draw seed 1 12 = 0 then 0 else min size (1 + draw seed 2 size)
  (List.range count).map (drawMember seed size theme against)

def genBattle (seed size : Nat) : Battle :=
  let seed := branch seed 0
  let attributes := drawAttributes (branch seed 1) size
  ⟨drawSide (branch seed 2) size attributes, drawSide (branch seed 3) size attributes⟩

end CombatPower.Generate
