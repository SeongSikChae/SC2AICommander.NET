import CombatPower.Damage

namespace CombatPower

/-- `loops` runs from the first attack to the last one. -/
structure Kill where
  attacks : Nat
  loops : Rat

def Attack.lifeAfter (a : Attack) (attacks : Nat) : Rat := (a.leaves (attacks * a.weapon.attacks)).life

/-- The target dies in the last attack: it is alive after one attack less and dead after all of them. -/
def IsKill (a : Attack) : Option Kill → Prop
  | none => a.reaches = false
  | some k =>
    a.reaches = true ∧ 1 ≤ k.attacks ∧ 0 < a.lifeAfter (k.attacks - 1) ∧ a.lifeAfter k.attacks = 0 ∧
      k.loops + a.weapon.interval = k.attacks * a.weapon.interval

instance (a : Attack) (out : Option Kill) : Decidable (IsKill a out) := by
  cases out <;> unfold IsKill <;> infer_instance

/-- How many strikes the target survives, plus one. -/
def Attack.deadlyStrikes (a : Attack) : Nat :=
  if a.remnant = 0 then a.absorbed + wholeUp (a.target.life / a.strike.onLife)
  else a.absorbed + 1 + wholeUp ((a.target.life - a.spill) / a.strike.onLife)

def kill (a : Attack) : Option Kill :=
  if a.reaches then
    let attacks := (a.deadlyStrikes + a.weapon.attacks - 1) / a.weapon.attacks
    some ⟨attacks, ((attacks - 1 : Nat) : Rat) * a.weapon.interval⟩
  else none

theorem life_le_lifeDamage (a : Attack) (n : Nat) : a.target.life ≤ a.lifeDamage n ↔ a.deadlyStrikes ≤ n := by
  have lPos : 0 < a.strike.onLife := (strikeOn_pos a.weapon a.level a.target).2.1
  have pos := a.target.life_pos
  by_cases h : n ≤ a.absorbed
  · have h1 : a.lifeDamage n = 0 := by simp [Attack.lifeDamage, h]
    have h2 : ¬ a.deadlyStrikes ≤ n := by
      unfold Attack.deadlyStrikes
      split
      · have : ¬ wholeUp (a.target.life / a.strike.onLife) ≤ 0 := by
          rw [wholeUp_le, div_le_iff lPos]; simp; grind
        omega
      · omega
    rw [h1]
    constructor
    · intro c; grind
    · intro c; exact absurd c h2
  · by_cases r : a.remnant = 0
    · have e : a.deadlyStrikes ≤ n ↔ wholeUp (a.target.life / a.strike.onLife) ≤ n - a.absorbed := by
        simp only [Attack.deadlyStrikes, r, ite_true]; omega
      rw [e, wholeUp_le, div_le_iff lPos]
      simp [Attack.lifeDamage, h, r]
    · have e : a.deadlyStrikes ≤ n ↔ wholeUp ((a.target.life - a.spill) / a.strike.onLife) ≤ n - a.absorbed - 1 := by
        simp only [Attack.deadlyStrikes, r, ite_false]; omega
      rw [e, wholeUp_le, div_le_iff lPos]
      simp only [Attack.lifeDamage, h, r, ite_false]
      constructor <;> intro c <;> grind

theorem leaves_life (a : Attack) (n : Nat) : (a.leaves n).life = atLeastZero (a.target.life - a.lifeDamage n) := by
  have pos := a.target.life_pos
  rw [leaves_eq]
  by_cases h : n ≤ a.absorbed
  · have : a.lifeDamage n = 0 := by simp [Attack.lifeDamage, h]
    simp only [h, ite_true, this, atLeastZero]; grind
  · simp only [h, ite_false]

theorem dead_iff (a : Attack) (n : Nat) : (a.leaves n).life = 0 ↔ a.deadlyStrikes ≤ n := by
  rw [← life_le_lifeDamage, leaves_life]
  unfold atLeastZero; grind

theorem alive_iff (a : Attack) (n : Nat) : 0 < (a.leaves n).life ↔ ¬ a.deadlyStrikes ≤ n := by
  rw [← dead_iff]
  have := (leaves_nonneg a n).2
  grind

theorem ceilDiv_le {s c n : Nat} (hc : 0 < c) : (s + c - 1) / c ≤ n ↔ s ≤ n * c := by
  rw [← Nat.lt_succ_iff, Nat.div_lt_iff_lt_mul hc, Nat.succ_mul]; omega

end CombatPower

theorem «R09-R2» : ∀ a : CombatPower.Attack, CombatPower.IsKill a (CombatPower.kill a) := by
  open CombatPower in
  intro a
  unfold kill
  split
  · rename_i h
    have hc := a.weapon.attacks_pos
    have pos : ¬ a.deadlyStrikes ≤ 0 := (alive_iff a 0).mp a.target.life_pos
    have least := fun n => ceilDiv_le (s := a.deadlyStrikes) (n := n) hc
    generalize e : (a.deadlyStrikes + a.weapon.attacks - 1) / a.weapon.attacks = k at least
    have one : 1 ≤ k := by
      have := least 0
      rw [Nat.zero_mul] at this
      omega
    refine ⟨h, one, ?_, ?_, ?_⟩
    · exact (alive_iff a _).mpr (fun c => by have := (least (k - 1)).mpr c; omega)
    · exact (dead_iff a _).mpr ((least k).mp (Nat.le_refl _))
    · obtain ⟨m, rfl⟩ : ∃ m, k = m + 1 := ⟨k - 1, by omega⟩
      change ((m + 1 - 1 : Nat) : Rat) * a.weapon.interval + a.weapon.interval = ((m + 1 : Nat) : Rat) * a.weapon.interval
      rw [Nat.add_sub_cancel, succ_cast]; grind
  · rename_i h
    unfold IsKill
    simpa using h

namespace CombatPower

/-- With any smaller number of attacks the target is still alive. -/
theorem kill_least (a : Attack) (k : Kill) (h : IsKill a (some k)) (n : Nat) (less : n < k.attacks) : 0 < a.lifeAfter n := by
  obtain ⟨_, _, alive, _, _⟩ := h
  unfold Attack.lifeAfter at *
  rw [alive_iff] at *
  intro c
  have := Nat.mul_le_mul_right a.weapon.attacks (show n ≤ k.attacks - 1 by omega)
  omega

/-- A weapon that reaches its target kills it in the end. -/
theorem kill_exists (a : Attack) (h : a.reaches = true) : ∃ n, a.lifeAfter n = 0 := by
  have := «R09-R2» a
  unfold kill at this
  simp only [h, ite_true] at this
  exact ⟨_, this.2.2.2.1⟩

theorem IsKill.unique {a : Attack} {x y : Option Kill} (hx : IsKill a x) (hy : IsKill a y) : x = y := by
  cases x with
  | none => cases y with
    | none => rfl
    | some y => exact absurd hy.1 (by simp [show a.reaches = false from hx])
  | some x => cases y with
    | none => exact absurd hx.1 (by simp [show a.reaches = false from hy])
    | some y =>
      have h1 := kill_least a x hx y.attacks
      have h2 := kill_least a y hy x.attacks
      have e : x.attacks = y.attacks := by
        have := hx.2.2.2.1; have := hy.2.2.2.1
        rcases Nat.lt_trichotomy x.attacks y.attacks with c | c | c
        · have := h2 c; grind
        · exact c
        · have := h1 c; grind
      have t1 := hx.2.2.2.2
      have t2 := hy.2.2.2.2
      rw [e] at t1
      have : x.loops = y.loops := by grind
      cases x; cases y; simp_all

end CombatPower
