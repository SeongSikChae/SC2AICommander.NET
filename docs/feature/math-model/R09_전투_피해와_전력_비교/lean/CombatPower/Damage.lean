import CombatPower.Basic

namespace CombatPower

/-- One weapon used on one target. -/
structure Attack where
  weapon : Weapon
  level : Nat
  target : Body

/-- How much shield and life go down. -/
structure Loss where
  shield : Rat
  life : Rat

structure Vitals where
  shield : Rat
  life : Rat

def Body.vitals (b : Body) : Vitals := ⟨b.shield, b.life⟩

def Attack.strike (a : Attack) : Strike := strikeOn a.weapon a.level a.target

def Attack.reaches (a : Attack) : Bool := a.weapon.reach.hits a.target.layer

/-- What one strike leaves. The part of a strike that breaks through the shield meets the armor and has no
least damage. -/
def land (s : Strike) (v : Vitals) : Vitals :=
  if v.shield = 0 then ⟨0, atLeastZero (v.life - s.onLife)⟩
  else if s.onShield ≤ v.shield then ⟨v.shield - s.onShield, v.life⟩
  else ⟨0, atLeastZero (v.life - atLeastZero (s.onShield - v.shield - s.armor))⟩

/-- What a number of strikes leaves, one after another. -/
def Attack.leaves (a : Attack) (strikes : Nat) : Vitals := strikes.repeat (land a.strike) a.target.vitals

/-- The loss is the difference between before and after all strikes of one attack. -/
def IsLoss (a : Attack) (out : Loss) : Prop :=
  if a.reaches then
    out.shield + (a.leaves a.weapon.attacks).shield = a.target.shield ∧
      out.life + (a.leaves a.weapon.attacks).life = a.target.life
  else out.shield = 0 ∧ out.life = 0

instance (a : Attack) (out : Loss) : Decidable (IsLoss a out) := by unfold IsLoss; infer_instance

/-- How many strikes the shield takes whole. -/
def Attack.absorbed (a : Attack) : Nat := wholeDown (a.target.shield / a.strike.onShield)

/-- The shield that is left for the first strike it cannot take whole. -/
def Attack.remnant (a : Attack) : Rat := a.target.shield - a.absorbed * a.strike.onShield

/-- What the strike that breaks the shield does to life. -/
def Attack.spill (a : Attack) : Rat := atLeastZero (a.strike.onShield - a.remnant - a.strike.armor)

/-- What a number of strikes would do to a life that never runs out. -/
def Attack.lifeDamage (a : Attack) (strikes : Nat) : Rat :=
  if strikes ≤ a.absorbed then 0
  else if a.remnant = 0 then ((strikes - a.absorbed : Nat) : Rat) * a.strike.onLife
  else a.spill + ((strikes - a.absorbed - 1 : Nat) : Rat) * a.strike.onLife

def loss (a : Attack) : Loss :=
  if a.reaches then
    let strikes := a.weapon.attacks
    ⟨if strikes ≤ a.absorbed then strikes * a.strike.onShield else a.target.shield,
      if a.target.life ≤ a.lifeDamage strikes then a.target.life else a.lifeDamage strikes⟩
  else ⟨0, 0⟩

theorem absorbed_le (a : Attack) : (a.absorbed : Rat) * a.strike.onShield ≤ a.target.shield := by
  have pos := (strikeOn_pos a.weapon a.level a.target).1
  have h := div_nonneg a.target.shield_nonneg pos
  exact (le_div_iff pos).mp ((le_wholeDown h).mp (Nat.le_refl _))

theorem lt_absorbed_succ (a : Attack) : a.target.shield < ((a.absorbed + 1 : Nat) : Rat) * a.strike.onShield := by
  have pos : 0 < a.strike.onShield := (strikeOn_pos a.weapon a.level a.target).1
  have h := div_nonneg a.target.shield_nonneg pos
  have : ¬ ((a.absorbed + 1 : Nat) : Rat) ≤ a.target.shield / a.strike.onShield := fun c => by
    have := (le_wholeDown h).mpr c
    unfold Attack.absorbed at this; omega
  rw [le_div_iff pos] at this
  grind

theorem succ_cast (n : Nat) : ((n + 1 : Nat) : Rat) = n + 1 := by simp [Rat.natCast_add]

theorem leaves_eq (a : Attack) (n : Nat) :
    a.leaves n = if n ≤ a.absorbed then ⟨a.target.shield - n * a.strike.onShield, a.target.life⟩
      else ⟨0, atLeastZero (a.target.life - a.lifeDamage n)⟩ := by
  obtain ⟨sPos, lPos, _⟩ := strikeOn_pos a.weapon a.level a.target
  change 0 < a.strike.onShield at sPos
  change 0 < a.strike.onLife at lPos
  have low := absorbed_le a
  have high := lt_absorbed_succ a
  rw [succ_cast] at high
  induction n with
  | zero => simp only [Attack.leaves, Nat.repeat, Body.vitals, Nat.zero_le, ite_true]; congr 1; grind
  | succ n ih =>
    have step : a.leaves (n + 1) = land a.strike (a.leaves n) := rfl
    rw [step, ih]
    by_cases h1 : n + 1 ≤ a.absorbed
    · have h2 : n ≤ a.absorbed := by omega
      have h3 := Rat.mul_le_mul_of_nonneg_right (Rat.natCast_le_natCast.mpr h1) (Rat.le_of_lt sPos)
      rw [succ_cast] at h3
      simp only [h1, h2, ite_true, land, succ_cast]
      have h4 : ¬ a.target.shield - n * a.strike.onShield = 0 := by grind
      have h5 : a.strike.onShield ≤ a.target.shield - n * a.strike.onShield := by grind
      simp only [h4, h5, ite_true, ite_false]
      congr 1; grind
    · by_cases h2 : n ≤ a.absorbed
      · have h3 : n = a.absorbed := by omega
        subst h3
        simp only [h1, h2, ite_true, ite_false, land, Attack.lifeDamage]
        by_cases h4 : a.remnant = 0
        · have h5 : a.target.shield - a.absorbed * a.strike.onShield = 0 := h4
          have : a.absorbed + 1 - a.absorbed = 1 := by omega
          simp only [h4, h5, ite_true, this]
          congr 2; grind
        · have h5 : ¬ a.target.shield - a.absorbed * a.strike.onShield = 0 := h4
          have h6 : ¬ a.strike.onShield ≤ a.target.shield - a.absorbed * a.strike.onShield := by grind
          have : a.absorbed + 1 - a.absorbed - 1 = 0 := by omega
          simp only [h5, h6, ite_false, this, Attack.spill, Attack.remnant]
          congr 2; grind
      · have grow : a.lifeDamage (n + 1) = a.lifeDamage n + a.strike.onLife := by
          simp only [Attack.lifeDamage, h1, h2, ite_false]
          have e1 : n + 1 - a.absorbed = (n - a.absorbed) + 1 := by omega
          have e2 : n + 1 - a.absorbed - 1 = (n - a.absorbed - 1) + 1 := by omega
          rw [e2, e1, succ_cast, succ_cast]
          split <;> grind
        simp only [h1, h2, ite_false, land, ite_true, grow]
        congr 1
        simp only [atLeastZero]; grind

theorem lifeDamage_nonneg (a : Attack) (n : Nat) : 0 ≤ a.lifeDamage n := by
  have lPos := Rat.le_of_lt (strikeOn_pos a.weapon a.level a.target).2.1
  have h1 := Rat.mul_nonneg (Rat.natCast_nonneg (a := n - a.absorbed)) lPos
  have h2 := Rat.mul_nonneg (Rat.natCast_nonneg (a := n - a.absorbed - 1)) lPos
  change 0 ≤ _ * a.strike.onLife at h1
  change 0 ≤ _ * a.strike.onLife at h2
  unfold Attack.lifeDamage
  split
  · grind
  · split
    · exact h1
    · have : 0 ≤ a.spill := by unfold Attack.spill atLeastZero; grind
      grind

/-- Every strike of an attack that reaches its target takes something. -/
theorem land_takes (s : Strike) (v : Vitals) (hs : 0 < s.onShield) (hl : 0 < s.onLife) (h : 0 < v.life)
    (h' : 0 ≤ v.shield) : (land s v).shield < v.shield ∨ (land s v).life < v.life := by
  unfold land atLeastZero
  grind

/-- Lower is at least as hurt. -/
def Vitals.Below (v w : Vitals) : Prop := v.shield ≤ w.shield ∧ v.life ≤ w.life

theorem land_nonneg (s : Strike) (v : Vitals) (h : 0 ≤ v.shield ∧ 0 ≤ v.life) :
    0 ≤ (land s v).shield ∧ 0 ≤ (land s v).life := by
  unfold land atLeastZero; grind

theorem atLeastZero_mono {x y : Rat} (h : x ≤ y) : atLeastZero x ≤ atLeastZero y := by unfold atLeastZero; grind

theorem atLeastZero_le {x y : Rat} (h : x ≤ y) (h' : 0 ≤ y) : atLeastZero x ≤ y := by unfold atLeastZero; grind

theorem land_below {s s' : Strike} {v v' : Vitals} (hs : s.onShield ≤ s'.onShield) (hl : s.onLife ≤ s'.onLife)
    (ha : s'.armor ≤ s.armor) (posLife : 0 < s.onLife)
    (least : s.onShield - s.armor ≤ s.onLife) (nonneg : 0 ≤ v'.shield) (life : 0 ≤ v.life) (h : v'.Below v) :
    (land s' v').Below (land s v) := by
  obtain ⟨h1, h2⟩ := h
  have broken : atLeastZero (s.onShield - v.shield - s.armor) ≤ atLeastZero (s'.onShield - v'.shield - s'.armor) :=
    atLeastZero_mono (by grind)
  have weak : atLeastZero (s.onShield - v.shield - s.armor) ≤ s'.onLife := atLeastZero_le (by grind) (by grind)
  have zero : 0 ≤ atLeastZero (s'.onShield - v'.shield - s'.armor) := by unfold atLeastZero; grind
  unfold Vitals.Below land
  by_cases e' : v'.shield = 0 <;> by_cases e : v.shield = 0
  · simp only [e, e', ite_true]; exact ⟨by grind, atLeastZero_mono (by grind)⟩
  · by_cases b : s.onShield ≤ v.shield
    · simp only [e, e', b, ite_true, ite_false]; exact ⟨by grind, atLeastZero_le (by grind) life⟩
    · simp only [e, e', b, ite_true, ite_false]; exact ⟨by grind, atLeastZero_mono (by grind)⟩
  · grind
  · by_cases b : s.onShield ≤ v.shield <;> by_cases b' : s'.onShield ≤ v'.shield
    · simp only [e, e', b, b', ite_true, ite_false]; constructor <;> grind
    · simp only [e, e', b, b', ite_true, ite_false]; exact ⟨by grind, atLeastZero_le (by grind) life⟩
    · grind
    · simp only [e, e', b, b', ite_false]; exact ⟨by grind, atLeastZero_mono (by grind)⟩

end CombatPower

theorem «R09-R1» : ∀ a : CombatPower.Attack, CombatPower.IsLoss a (CombatPower.loss a) := by
  open CombatPower in
  intro a
  unfold IsLoss loss
  split
  · have h := leaves_eq a a.weapon.attacks
    have hd := lifeDamage_nonneg a a.weapon.attacks
    have hp := a.target.life_pos
    rw [h]
    by_cases c : a.weapon.attacks ≤ a.absorbed
    · have : a.lifeDamage a.weapon.attacks = 0 := by simp [Attack.lifeDamage, c]
      simp only [c, ite_true, this]
      constructor <;> grind
    · simp only [c, ite_false, atLeastZero]
      constructor <;> grind
  · exact ⟨rfl, rfl⟩

namespace CombatPower

theorem leaves_nonneg (a : Attack) (n : Nat) : 0 ≤ (a.leaves n).shield ∧ 0 ≤ (a.leaves n).life := by
  induction n with
  | zero => exact ⟨a.target.shield_nonneg, Rat.le_of_lt a.target.life_pos⟩
  | succ n ih => exact land_nonneg a.strike _ ih

theorem leaves_drop (a : Attack) (n : Nat) : (a.leaves (n + 1)).Below (a.leaves n) := by
  obtain ⟨sPos, lPos, _⟩ := strikeOn_pos a.weapon a.level a.target
  have h := leaves_nonneg a n
  change (land a.strike (a.leaves n)).Below (a.leaves n)
  change 0 < a.strike.onShield at sPos
  change 0 < a.strike.onLife at lPos
  unfold Vitals.Below land atLeastZero
  grind

/-- A stronger strike on the same shield and life never leaves more. -/
theorem leaves_below {a a' : Attack} (same : a'.target.vitals = a.target.vitals)
    (hs : a.strike.onShield ≤ a'.strike.onShield) (hl : a.strike.onLife ≤ a'.strike.onLife)
    (ha : a'.strike.armor ≤ a.strike.armor) (least : a.strike.onShield - a.strike.armor ≤ a.strike.onLife) (n : Nat) :
    (a'.leaves n).Below (a.leaves n) := by
  induction n with
  | zero =>
    change a'.target.vitals.Below a.target.vitals
    rw [same]; exact ⟨Rat.le_refl, Rat.le_refl⟩
  | succ n ih =>
    exact land_below hs hl ha (strikeOn_pos a.weapon a.level a.target).2.1 least (leaves_nonneg a' n).1
      (leaves_nonneg a n).2 ih

theorem breakthrough_le (a : Attack) : a.strike.onShield - a.strike.armor ≤ a.strike.onLife := by
  have h0 : 0 ≤ ((a.target.totalArmor : Nat) : Rat) := Rat.natCast_nonneg
  simp only [Attack.strike, strikeOn, lessened]
  generalize a.weapon.strength a.level a.target.attributes = d
  by_cases h1 : d ≤ a.target.shieldLevel <;> by_cases h2 : d ≤ a.target.totalArmor
  · simp only [h1, h2, ite_true]; grind
  · have : ((1 : Nat) : Rat) ≤ ((d - a.target.totalArmor : Nat) : Rat) := Rat.natCast_le_natCast.mpr (by omega)
    simp only [h1, h2, ite_true, ite_false]; grind
  · have : ((d - a.target.shieldLevel : Nat) : Rat) ≤ (a.target.totalArmor : Rat) := Rat.natCast_le_natCast.mpr (by omega)
    simp only [h1, h2, ite_true, ite_false]; grind
  · have : ((d - a.target.shieldLevel : Nat) : Rat) ≤ ((d - a.target.totalArmor + a.target.totalArmor : Nat) : Rat) :=
      Rat.natCast_le_natCast.mpr (by omega)
    rw [Rat.natCast_add] at this
    simp only [h1, h2, ite_false]; grind

/-- The loss and what is left make up what was there. -/
theorem loss_add_leaves (a : Attack) (h : a.reaches = true) :
    (loss a).shield + (a.leaves a.weapon.attacks).shield = a.target.shield ∧
      (loss a).life + (a.leaves a.weapon.attacks).life = a.target.life := by
  have := «R09-R1» a
  unfold IsLoss at this
  simpa only [h, ite_true] using this

/-- An attack that reaches its target always takes some shield or some life. -/
theorem loss_takes (a : Attack) (h : a.reaches = true) : 0 < (loss a).shield ∨ 0 < (loss a).life := by
  obtain ⟨n, hn⟩ : ∃ n, a.weapon.attacks = n + 1 := ⟨a.weapon.attacks - 1, by have := a.weapon.attacks_pos; omega⟩
  obtain ⟨h1, h2⟩ := loss_add_leaves a h
  obtain ⟨sPos, lPos, _⟩ := strikeOn_pos a.weapon a.level a.target
  have rest := fun m => leaves_drop a m
  have start : (a.leaves 1).shield < a.target.shield ∨ (a.leaves 1).life < a.target.life :=
    land_takes a.strike a.target.vitals sPos lPos a.target.life_pos a.target.shield_nonneg
  have lower : (a.leaves (n + 1)).Below (a.leaves 1) := by
    clear hn
    induction n with
    | zero => exact ⟨Rat.le_refl, Rat.le_refl⟩
    | succ n ih => exact ⟨Rat.le_trans (rest (n + 1)).1 ih.1, Rat.le_trans (rest (n + 1)).2 ih.2⟩
  rw [hn] at h1 h2
  obtain ⟨l1, l2⟩ := lower
  grind

theorem loss_mono {a a' : Attack} (same : a'.target.vitals = a.target.vitals) (reach : a'.reaches = a.reaches)
    (attacks : a'.weapon.attacks = a.weapon.attacks) (hs : a.strike.onShield ≤ a'.strike.onShield)
    (hl : a.strike.onLife ≤ a'.strike.onLife) (ha : a'.strike.armor ≤ a.strike.armor) :
    (loss a).shield ≤ (loss a').shield ∧ (loss a).life ≤ (loss a').life := by
  by_cases h : a.reaches = true
  · obtain ⟨h1, h2⟩ := loss_add_leaves a h
    obtain ⟨h3, h4⟩ := loss_add_leaves a' (reach.trans h)
    obtain ⟨h5, h6⟩ := leaves_below same hs hl ha (breakthrough_le a) a.weapon.attacks
    have h7 : a'.target.shield = a.target.shield := congrArg Vitals.shield same
    have h8 : a'.target.life = a.target.life := congrArg Vitals.life same
    rw [attacks] at h3 h4
    constructor <;> grind
  · have h' : ¬ a'.reaches = true := by rw [reach]; exact h
    simp [loss, h, h']

/-- More attack levels never do less. -/
theorem loss_mono_level (a : Attack) {level : Nat} (h : a.level ≤ level) :
    (loss a).shield ≤ (loss { a with level }).shield ∧ (loss a).life ≤ (loss { a with level }).life :=
  loss_mono rfl rfl rfl (lessened_mono (strength_mono _ h _) (Nat.le_refl _))
    (lessened_mono (strength_mono _ h _) (Nat.le_refl _)) Rat.le_refl

def Attack.withArmor (a : Attack) (armor armorLevel shieldLevel : Nat) : Attack :=
  { a with target := { a.target with armor, armorLevel, shieldLevel } }

/-- More armor, armor levels or shield levels on the target never let more through. -/
theorem loss_antitone_armor (a : Attack) {armor armorLevel shieldLevel : Nat} (h1 : a.target.armor ≤ armor)
    (h2 : a.target.armorLevel ≤ armorLevel) (h3 : a.target.shieldLevel ≤ shieldLevel) :
    (loss (a.withArmor armor armorLevel shieldLevel)).shield ≤ (loss a).shield ∧
      (loss (a.withArmor armor armorLevel shieldLevel)).life ≤ (loss a).life := by
  have total : a.target.totalArmor ≤ (a.withArmor armor armorLevel shieldLevel).target.totalArmor :=
    Nat.add_le_add h1 h2
  exact loss_mono (a := a.withArmor armor armorLevel shieldLevel) (a' := a) rfl rfl rfl
    (lessened_mono (Nat.le_refl _) h3) (lessened_mono (Nat.le_refl _) total) (Rat.natCast_le_natCast.mpr total)

end CombatPower
