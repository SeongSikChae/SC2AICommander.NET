namespace CombatPower

/-- Where a unit can be hit. A Colossus is on both layers. -/
inductive Layer where
  | ground
  | air
  | both

/-- What a weapon can be aimed at. -/
inductive Reach where
  | ground
  | air
  | any

def Layer.onGround : Layer → Bool
  | .ground => true
  | .air => false
  | .both => true

def Layer.inAir : Layer → Bool
  | .ground => false
  | .air => true
  | .both => true

def Reach.hits : Reach → Layer → Bool
  | .ground, l => l.onGround
  | .air, l => l.inAir
  | .any, _ => true

inductive Attribute where
  | light
  | armored
  | biological
  | mechanical
  | robotic
  | psionic
  | massive
  | structure
  | hover
  | heroic
  | summoned

/-- An injective encoding, so that equality is decided without the generated `ctorIdx`, whose compiled
form is a replacement. -/
def Attribute.code : Attribute → Nat
  | .light => 0
  | .armored => 1
  | .biological => 2
  | .mechanical => 3
  | .robotic => 4
  | .psionic => 5
  | .massive => 6
  | .structure => 7
  | .hover => 8
  | .heroic => 9
  | .summoned => 10

theorem Attribute.code_injective (a b : Attribute) : a.code = b.code ↔ a = b := by
  cases a <;> cases b <;> simp [Attribute.code]

instance : DecidableEq Attribute := fun a b => decidable_of_iff _ (Attribute.code_injective a b)

/-- Extra damage against one attribute. -/
structure Bonus where
  against : Attribute
  damage : Nat
  perLevel : Nat

structure Weapon where
  reach : Reach
  damage : Nat
  perLevel : Nat
  attacks : Nat
  interval : Rat
  bonuses : List Bonus
  attacks_pos : 0 < attacks
  interval_pos : 0 < interval

/-- A unit as something that is hit. -/
structure Body where
  layer : Layer
  attributes : List Attribute
  armor : Nat
  armorLevel : Nat
  shieldLevel : Nat
  life : Rat
  shield : Rat
  life_pos : 0 < life
  shield_nonneg : 0 ≤ shield

def Bonus.amount (level : Nat) (attributes : List Attribute) (b : Bonus) : Nat :=
  if b.against ∈ attributes then b.damage + level * b.perLevel else 0

/-- What one strike carries before armor. -/
def Weapon.strength (w : Weapon) (level : Nat) (attributes : List Attribute) : Nat :=
  w.damage + level * w.perLevel + (w.bonuses.map (Bonus.amount level attributes)).sum

/-- One half is the least that a strike does. -/
def lessened (strength taken : Nat) : Rat := if strength ≤ taken then 1 / 2 else ((strength - taken : Nat) : Rat)

/-- One strike as it lands on shield and on life. -/
structure Strike where
  onShield : Rat
  onLife : Rat
  armor : Rat

def Body.totalArmor (b : Body) : Nat := b.armor + b.armorLevel

def strikeOn (w : Weapon) (level : Nat) (b : Body) : Strike :=
  { onShield := lessened (w.strength level b.attributes) b.shieldLevel
    onLife := lessened (w.strength level b.attributes) b.totalArmor
    armor := b.totalArmor }

def atLeastZero (x : Rat) : Rat := if x ≤ 0 then 0 else x

theorem lessened_ge (strength taken : Nat) : 1 / 2 ≤ lessened strength taken := by
  unfold lessened
  split
  · grind
  · have : ((1 : Nat) : Rat) ≤ ((strength - taken : Nat) : Rat) := Rat.natCast_le_natCast.mpr (by omega)
    grind

theorem lessened_mono {strength strength' taken taken' : Nat} (hs : strength ≤ strength') (ht : taken' ≤ taken) :
    lessened strength taken ≤ lessened strength' taken' := by
  by_cases h : strength ≤ taken
  · have := lessened_ge strength' taken'
    simp only [lessened, h, ite_true] at *
    exact this
  · have h' : ¬ strength' ≤ taken' := by omega
    simp only [lessened, h, h', ite_false]
    exact Rat.natCast_le_natCast.mpr (by omega)

theorem strikeOn_pos (w : Weapon) (level : Nat) (b : Body) :
    0 < (strikeOn w level b).onShield ∧ 0 < (strikeOn w level b).onLife ∧ 0 ≤ (strikeOn w level b).armor := by
  have h1 := lessened_ge (w.strength level b.attributes) b.shieldLevel
  have h2 := lessened_ge (w.strength level b.attributes) b.totalArmor
  refine ⟨?_, ?_, Rat.natCast_nonneg⟩ <;> simp only [strikeOn] <;> grind

theorem sum_map_le {α : Type} (f g : α → Nat) (h : ∀ a, f a ≤ g a) (l : List α) : (l.map f).sum ≤ (l.map g).sum := by
  induction l with
  | nil => simp
  | cons a rest ih => simp only [List.map_cons, List.sum_cons]; have := h a; omega

theorem strength_mono (w : Weapon) {level level' : Nat} (h : level ≤ level') (attributes : List Attribute) :
    w.strength level attributes ≤ w.strength level' attributes := by
  have h1 := Nat.mul_le_mul_right w.perLevel h
  have h2 := sum_map_le (Bonus.amount level attributes) (Bonus.amount level' attributes) (fun b => by
    have := Nat.mul_le_mul_right b.perLevel h
    unfold Bonus.amount; split <;> omega) w.bonuses
  unfold Weapon.strength; omega

/-- The least whole number that is not below `q`. -/
def wholeUp (q : Rat) : Nat := q.ceil.toNat

/-- The greatest whole number that is not above `q`. -/
def wholeDown (q : Rat) : Nat := q.floor.toNat

theorem wholeUp_le {q : Rat} {n : Nat} : wholeUp q ≤ n ↔ q ≤ (n : Rat) := by
  unfold wholeUp
  rw [Int.toNat_le, Rat.ceil_le_iff]
  exact Iff.rfl

theorem le_wholeDown {q : Rat} (h : 0 ≤ q) {n : Nat} : n ≤ wholeDown q ↔ (n : Rat) ≤ q := by
  unfold wholeDown
  have : 0 ≤ q.floor := Rat.le_floor_iff.mpr (by simpa using h)
  rw [Int.le_toNat this, Rat.le_floor_iff]
  exact Iff.rfl

theorem le_div_iff {a b c : Rat} (hc : 0 < c) : a ≤ b / c ↔ a * c ≤ b := by
  have := Rat.div_lt_iff (a := b) (c := a) hc
  grind

theorem div_le_iff {a b c : Rat} (hc : 0 < c) : b / c ≤ a ↔ b ≤ a * c := by
  have := Rat.lt_div_iff (a := a) (b := b) hc
  grind

theorem div_nonneg {a b : Rat} (ha : 0 ≤ a) (hb : 0 < b) : 0 ≤ a / b := (le_div_iff hb).mpr (by grind)

end CombatPower
