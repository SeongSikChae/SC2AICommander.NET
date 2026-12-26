import CombatPower.Basic

namespace CombatPower

structure Fighter where
  weapons : List Weapon
  level : Nat
  body : Body

structure Battle where
  ours : List Fighter
  enemies : List Fighter

/-- `ours` is the time that our army needs to destroy every enemy that is a threat to it, and `enemies` the
time that the enemies need to destroy each of ours that is a threat to them. `none` is never. -/
structure Forecast where
  ours : Option Rat
  enemies : Option Rat

def Fighter.canHit (f : Fighter) (b : Body) : Bool := f.weapons.any fun w => w.reach.hits b.layer

/-- A threat can hit at least one of `side`. -/
def Fighter.threatens (f : Fighter) (side : List Fighter) : Bool := side.any fun g => f.canHit g.body

/-- The first weapon that reaches the target and whose strike is not weaker than that of any other weapon
that reaches it. -/
def Fighter.chosen (f : Fighter) (b : Body) : Option Weapon :=
  f.weapons.find? fun w => w.reach.hits b.layer &&
    f.weapons.all fun v => !v.reach.hits b.layer || decide (v.strength f.level b.attributes ≤ w.strength f.level b.attributes)

/-- Damage per loop on shield and on life. -/
structure Rate where
  shield : Rat
  life : Rat

def Weapon.rate (w : Weapon) (level : Nat) (b : Body) : Rate :=
  let s := strikeOn w level b
  ⟨w.attacks * s.onShield / w.interval, w.attacks * s.onLife / w.interval⟩

def rateOf (level : Nat) (b : Body) : Option Weapon → Rate
  | some w => w.rate level b
  | none => ⟨0, 0⟩

def Fighter.rate (f : Fighter) (b : Body) : Rate := rateOf f.level b (f.chosen b)

def total {α : Type} (f : α → Rat) : List α → Rat
  | [] => 0
  | a :: rest => f a + total f rest

def killTime (army : List Fighter) (b : Body) : Rat :=
  b.shield / total (fun f => (f.rate b).shield) army + b.life / total (fun f => (f.rate b).life) army

def threats (army targets : List Fighter) : List Fighter := targets.filter (·.threatens army)

/-- The relative error that a computed time may have. -/
def tolerance : Rat := 1 / 4194304

/-- How long `army` needs to destroy the threats among `targets`, one after another. -/
def IsClearTime (army targets : List Fighter) : Option Rat → Prop
  | none => ∃ t ∈ threats army targets, ∀ f ∈ army, f.canHit t.body = false
  | some time =>
    (∀ t ∈ threats army targets, ∃ f ∈ army, f.canHit t.body = true) ∧
      let exact := total (fun t => killTime army t.body) (threats army targets)
      time - exact ≤ exact * tolerance ∧ exact - time ≤ exact * tolerance

instance (army targets : List Fighter) (out : Option Rat) : Decidable (IsClearTime army targets out) := by
  cases out <;> unfold IsClearTime <;> infer_instance

def IsForecast (b : Battle) (out : Forecast) : Prop :=
  IsClearTime b.ours b.enemies out.ours ∧ IsClearTime b.enemies b.ours out.enemies

instance (b : Battle) (out : Forecast) : Decidable (IsForecast b out) := by unfold IsForecast; infer_instance

/-- Goes through the weapons once and replaces the best one so far only by a stronger one. -/
def bestOf (level : Nat) (b : Body) : Option Weapon → List Weapon → Option Weapon
  | best, [] => best
  | none, w :: rest => bestOf level b (if w.reach.hits b.layer then some w else none) rest
  | some v, w :: rest =>
    bestOf level b
      (if w.reach.hits b.layer && decide (v.strength level b.attributes < w.strength level b.attributes) then some w
        else some v) rest

/-- The damage per loop of a whole army, or `none` when nobody reaches the target. -/
def armyRate (b : Body) : List Fighter → Option Rate
  | [] => none
  | f :: rest =>
    match bestOf f.level b none f.weapons, armyRate b rest with
    | none, others => others
    | some w, none => some (w.rate f.level b)
    | some w, some r => some ⟨(w.rate f.level b).shield + r.shield, (w.rate f.level b).life + r.life⟩

def clearTime (army : List Fighter) : List Fighter → Option Rat
  | [] => some 0
  | t :: rest =>
    if t.threatens army then
      match armyRate t.body army, clearTime army rest with
      | some r, some time => some (t.body.shield / r.shield + t.body.life / r.life + time)
      | _, _ => none
    else clearTime army rest

def forecast (b : Battle) : Forecast := ⟨clearTime b.ours b.enemies, clearTime b.enemies b.ours⟩

theorem total_nonneg {α : Type} (f : α → Rat) (h : ∀ a, 0 ≤ f a) (l : List α) : 0 ≤ total f l := by
  induction l with
  | nil => simp [total]
  | cons a rest ih => simp only [total]; have := h a; grind

theorem total_zero {α : Type} (f : α → Rat) (l : List α) (h : ∀ a ∈ l, f a = 0) : total f l = 0 := by
  induction l with
  | nil => rfl
  | cons a rest ih =>
    rw [total, h a (by simp), ih fun x m => h x (by simp [m]), Rat.zero_add]

theorem rate_pos (w : Weapon) (level : Nat) (b : Body) : 0 < (w.rate level b).shield ∧ 0 < (w.rate level b).life := by
  obtain ⟨h1, h2, _⟩ := strikeOn_pos w level b
  have h3 : 0 < (w.attacks : Rat) := Rat.natCast_pos.mpr w.attacks_pos
  constructor
  · exact (Rat.lt_div_iff w.interval_pos).mpr (by rw [Rat.zero_mul]; exact Rat.mul_pos h3 h1)
  · exact (Rat.lt_div_iff w.interval_pos).mpr (by rw [Rat.zero_mul]; exact Rat.mul_pos h3 h2)

/-- `w` is the first of the strongest weapons in `l` that reach the target. -/
def Leads (level : Nat) (b : Body) (l : List Weapon) (w : Weapon) : Prop :=
  ∃ before after, l = before ++ w :: after ∧ w.reach.hits b.layer = true ∧
    (∀ v ∈ before, v.reach.hits b.layer = true → v.strength level b.attributes < w.strength level b.attributes) ∧
    ∀ v ∈ after, v.reach.hits b.layer = true → v.strength level b.attributes ≤ w.strength level b.attributes

theorem bestOf_leads (level : Nat) (b : Body) (rest : List Weapon) : ∀ (seen : List Weapon) (best : Option Weapon),
    (match best with
      | none => ∀ v ∈ seen, v.reach.hits b.layer = false
      | some w => Leads level b seen w) →
    match bestOf level b best rest with
      | none => ∀ v ∈ seen ++ rest, v.reach.hits b.layer = false
      | some w => Leads level b (seen ++ rest) w := by
  induction rest with
  | nil => intro seen best h; simpa [bestOf] using h
  | cons w rest ih =>
    intro seen best h
    have e : seen ++ w :: rest = (seen ++ [w]) ++ rest := by simp
    rw [e]
    cases best with
    | none =>
      simp only [bestOf]
      apply ih
      by_cases r : w.reach.hits b.layer = true
      · simp only [r, ite_true]
        exact ⟨seen, [], by simp, r, fun v m c => by simp [h v m] at c, by simp⟩
      · simp only [r]
        intro v m
        rcases List.mem_append.mp m with m | m
        · exact h v m
        · simp only [List.mem_singleton] at m; subst m; simpa using r
    | some v =>
      simp only [bestOf]
      apply ih
      obtain ⟨before, after, split, reach, h1, h2⟩ := h
      by_cases c : w.reach.hits b.layer = true ∧ v.strength level b.attributes < w.strength level b.attributes
      · simp only [c, decide_true, Bool.and_self, ite_true]
        refine ⟨seen, [], by simp, c.1, fun u m r => ?_, by simp⟩
        rw [split] at m
        rcases List.mem_append.mp m with m | m
        · exact Nat.lt_trans (h1 u m r) c.2
        · rcases List.mem_cons.mp m with m | m
          · subst m; exact c.2
          · exact Nat.lt_of_le_of_lt (h2 u m r) c.2
      · have : (w.reach.hits b.layer && decide (v.strength level b.attributes < w.strength level b.attributes)) = false := by
          rw [Bool.eq_false_iff]; intro d; simp only [Bool.and_eq_true, decide_eq_true_eq] at d; exact c d
        simp only [this]
        refine ⟨before, after ++ [w], by simp [split], reach, h1, fun u m r => ?_⟩
        rcases List.mem_append.mp m with m | m
        · exact h2 u m r
        · simp only [List.mem_singleton] at m; subst m
          exact Nat.le_of_not_lt fun d => c ⟨r, d⟩

theorem bestOf_eq (f : Fighter) (b : Body) : bestOf f.level b none f.weapons = f.chosen b := by
  have h := bestOf_leads f.level b f.weapons [] none (by simp)
  simp only [List.nil_append] at h
  unfold Fighter.chosen
  cases e : bestOf f.level b none f.weapons with
  | none =>
    rw [e] at h
    symm; rw [List.find?_eq_none]
    intro v m; simp [h v m]
  | some w =>
    rw [e] at h
    obtain ⟨before, after, split, reach, h1, h2⟩ := h
    symm; rw [List.find?_eq_some_iff_append]
    refine ⟨?_, before, after, split, fun v m => ?_⟩
    · simp only [reach, Bool.true_and, List.all_eq_true, Bool.or_eq_true, Bool.not_eq_true', decide_eq_true_eq]
      intro v m
      rw [split] at m
      by_cases r : v.reach.hits b.layer = true
      · right
        rcases List.mem_append.mp m with m | m
        · exact Nat.le_of_lt (h1 v m r)
        · rcases List.mem_cons.mp m with m | m
          · subst m; exact Nat.le_refl _
          · exact h2 v m r
      · left; simpa using r
    · rw [Bool.not_eq_true', Bool.and_eq_false_iff]
      by_cases r : v.reach.hits b.layer = true
      · right
        rw [List.all_eq_false]
        refine ⟨w, by rw [split]; simp, ?_⟩
        have := h1 v m r
        simp only [reach, Bool.not_true, Bool.false_or, decide_eq_true_eq]
        omega
      · left; simpa using r

theorem chosen_none_iff (f : Fighter) (b : Body) : f.chosen b = none ↔ f.canHit b = false := by
  have h := bestOf_leads f.level b f.weapons [] none (by simp)
  simp only [List.nil_append, bestOf_eq] at h
  cases e : f.chosen b with
  | none =>
    rw [e] at h
    simp only [Fighter.canHit, List.any_eq_false, true_iff]
    intro v m; simp [h v m]
  | some w =>
    rw [e] at h
    obtain ⟨before, after, split, reach, _⟩ := h
    simp only [reduceCtorEq, false_iff, Bool.not_eq_false, Fighter.canHit, List.any_eq_true]
    exact ⟨w, by rw [split]; simp, reach⟩

theorem fighter_rate (f : Fighter) (b : Body) :
    (f.canHit b = false ∧ f.rate b = ⟨0, 0⟩) ∨ (f.canHit b = true ∧ 0 < (f.rate b).shield ∧ 0 < (f.rate b).life) := by
  cases e : f.chosen b with
  | none => left; exact ⟨(chosen_none_iff f b).mp e, by simp [Fighter.rate, e, rateOf]⟩
  | some w =>
    right
    have : f.canHit b ≠ false := fun c => by rw [(chosen_none_iff f b).mpr c] at e; cases e
    exact ⟨by simpa using this, by simpa [Fighter.rate, e, rateOf] using rate_pos w f.level b⟩

theorem armyRate_eq (b : Body) (army : List Fighter) :
    armyRate b army = if army.any (·.canHit b) then
      some ⟨total (fun f => (f.rate b).shield) army, total (fun f => (f.rate b).life) army⟩ else none := by
  induction army with
  | nil => simp [armyRate]
  | cons f rest ih =>
    simp only [armyRate, bestOf_eq, ih, List.any_cons, total]
    cases e : f.chosen b with
    | none =>
      have h := (chosen_none_iff f b).mp e
      have : f.rate b = ⟨0, 0⟩ := by simp [Fighter.rate, e, rateOf]
      simp [h, this, Rat.zero_add]
    | some w =>
      have h : f.canHit b = true := by
        have : f.canHit b ≠ false := fun c => by rw [(chosen_none_iff f b).mpr c] at e; cases e
        simpa using this
      have r : f.rate b = w.rate f.level b := by simp [Fighter.rate, e, rateOf]
      by_cases c : rest.any (·.canHit b) = true
      · simp [h, r, c]
      · have zero : ∀ g ∈ rest, g.rate b = ⟨0, 0⟩ := fun g m => by
          rcases fighter_rate g b with k | k
          · exact k.2
          · exact absurd (List.any_eq_true.mpr ⟨g, m, k.1⟩) c
        have z1 : total (fun f => (f.rate b).shield) rest = 0 := total_zero _ _ fun g m => by rw [zero g m]
        have z2 : total (fun f => (f.rate b).life) rest = 0 := total_zero _ _ fun g m => by rw [zero g m]
        simp [h, r, c, z1, z2, Rat.add_zero]

/-- The time without rounding. -/
theorem clearTime_eq (army targets : List Fighter) :
    clearTime army targets = if (threats army targets).all (fun t => army.any (·.canHit t.body)) then
      some (total (fun t => killTime army t.body) (threats army targets)) else none := by
  induction targets with
  | nil => simp [clearTime, threats, total]
  | cons t rest ih =>
    unfold threats at *
    by_cases h : t.threatens army = true
    · simp only [clearTime, h, ite_true, List.filter_cons, armyRate_eq, ih, List.all_cons, total, killTime]
      by_cases c : army.any (·.canHit t.body) = true <;>
        by_cases d : (rest.filter (·.threatens army)).all (fun t => army.any (·.canHit t.body)) = true <;> simp [c, d]
    · simp only [clearTime, h, List.filter_cons, ih]
      simp

theorem killTime_nonneg (army : List Fighter) (b : Body) : 0 ≤ killTime army b := by
  have nonneg : ∀ f : Fighter, 0 ≤ (f.rate b).shield ∧ 0 ≤ (f.rate b).life := fun f => by
    rcases fighter_rate f b with h | h
    · rw [h.2]; exact ⟨Rat.le_refl, Rat.le_refl⟩
    · exact ⟨Rat.le_of_lt h.2.1, Rat.le_of_lt h.2.2⟩
  have part : ∀ x y : Rat, 0 ≤ x → 0 ≤ y → 0 ≤ x / y := fun x y hx hy => by
    by_cases z : y = 0
    · rw [z, Rat.div_def, Rat.inv_zero, Rat.mul_zero]; exact Rat.le_refl
    · exact div_nonneg hx (by grind)
  exact Rat.add_nonneg (part _ _ b.shield_nonneg (total_nonneg _ (fun f => (nonneg f).1) army))
    (part _ _ (Rat.le_of_lt b.life_pos) (total_nonneg _ (fun f => (nonneg f).2) army))

theorem clearTime_correct (army targets : List Fighter) : IsClearTime army targets (clearTime army targets) := by
  rw [clearTime_eq]
  split
  · rename_i h
    simp only [List.all_eq_true, List.any_eq_true] at h
    refine ⟨h, ?_⟩
    have exact := total_nonneg (fun t : Fighter => killTime army t.body) (fun t => killTime_nonneg army t.body) (threats army targets)
    have : 0 ≤ total (fun t => killTime army t.body) (threats army targets) * tolerance :=
      Rat.mul_nonneg exact (by unfold tolerance; grind)
    constructor <;> grind
  · rename_i h
    simp only [List.all_eq_true, List.any_eq_true] at h
    unfold IsClearTime
    apply Classical.byContradiction
    intro c
    apply h
    intro t m
    apply Classical.byContradiction
    intro d
    exact c ⟨t, m, fun f n => by
      cases e : f.canHit t.body
      · rfl
      · exact absurd ⟨f, n, e⟩ d⟩

end CombatPower

theorem «R09-R3» : ∀ b : CombatPower.Battle, CombatPower.IsForecast b (CombatPower.forecast b) := fun b =>
  ⟨CombatPower.clearTime_correct b.ours b.enemies, CombatPower.clearTime_correct b.enemies b.ours⟩
