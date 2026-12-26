import CombatPower.Power

namespace CombatPower

/-- `x` is not later than `y`, where `none` is never. -/
def NoLater : Option Rat → Option Rat → Prop
  | _, none => True
  | none, some _ => False
  | some x, some y => x ≤ y

theorem NoLater.refl (x : Option Rat) : NoLater x x := by cases x <;> simp [NoLater]

theorem total_perm {α : Type} (f : α → Rat) {l l' : List α} (h : l.Perm l') : total f l = total f l' := by
  induction h with
  | nil => rfl
  | cons a _ ih => simp only [total, ih]
  | swap a b l => simp only [total]; grind
  | trans _ _ h1 h2 => exact h1.trans h2

theorem any_perm {α : Type} (p : α → Bool) {l l' : List α} (h : l.Perm l') : l.any p = l'.any p := by
  rw [Bool.eq_iff_iff, List.any_eq_true, List.any_eq_true]
  constructor
  · rintro ⟨a, m, c⟩; exact ⟨a, h.mem_iff.mp m, c⟩
  · rintro ⟨a, m, c⟩; exact ⟨a, h.mem_iff.mpr m, c⟩

theorem killTime_perm {army army' : List Fighter} (h : army.Perm army') (b : Body) : killTime army b = killTime army' b := by
  unfold killTime; rw [total_perm _ h, total_perm _ h]

theorem clearTime_army_perm {army army' : List Fighter} (h : army.Perm army') (targets : List Fighter) :
    clearTime army targets = clearTime army' targets := by
  have e1 : threats army targets = threats army' targets := by
    unfold threats Fighter.threatens
    exact List.filter_congr fun t _ => any_perm _ h
  have e2 : (fun t : Fighter => killTime army t.body) = fun t => killTime army' t.body := funext fun t => killTime_perm h t.body
  have e3 : (fun t : Fighter => army.any (·.canHit t.body)) = fun t => army'.any (·.canHit t.body) :=
    funext fun t => any_perm _ h
  rw [clearTime_eq, clearTime_eq, e1, e2, e3]

theorem clearTime_targets_perm (army : List Fighter) {targets targets' : List Fighter} (h : targets.Perm targets') :
    clearTime army targets = clearTime army targets' := by
  have e : (threats army targets).Perm (threats army targets') := h.filter _
  have a : (threats army targets).all (fun t => army.any (·.canHit t.body)) =
      (threats army targets').all (fun t => army.any (·.canHit t.body)) := by
    rw [Bool.eq_iff_iff, List.all_eq_true, List.all_eq_true]
    exact ⟨fun c t m => c t (e.mem_iff.mpr m), fun c t m => c t (e.mem_iff.mp m)⟩
  rw [clearTime_eq, clearTime_eq, a, total_perm _ e]

theorem fighter_rate_nonneg (f : Fighter) (b : Body) : 0 ≤ (f.rate b).shield ∧ 0 ≤ (f.rate b).life := by
  rcases fighter_rate f b with h | h
  · rw [h.2]; exact ⟨Rat.le_refl, Rat.le_refl⟩
  · exact ⟨Rat.le_of_lt h.2.1, Rat.le_of_lt h.2.2⟩

theorem div_antitone {n a b : Rat} (hn : 0 ≤ n) (ha : 0 < a) (hab : a ≤ b) : n / b ≤ n / a := by
  have hb : 0 < b := Std.lt_of_lt_of_le ha hab
  rw [div_le_iff hb]
  have h1 : n / a * a = n := Rat.div_mul_cancel (by grind)
  have h2 := Rat.mul_le_mul_of_nonneg_left hab (div_nonneg hn ha)
  grind

theorem army_rate_pos {army : List Fighter} {b : Body} (h : army.any (·.canHit b) = true) :
    0 < total (fun f => (f.rate b).shield) army ∧ 0 < total (fun f => (f.rate b).life) army := by
  induction army with
  | nil => simp at h
  | cons f rest ih =>
    have n1 := total_nonneg (fun f : Fighter => (f.rate b).shield) (fun f => (fighter_rate_nonneg f b).1) rest
    have n2 := total_nonneg (fun f : Fighter => (f.rate b).life) (fun f => (fighter_rate_nonneg f b).2) rest
    simp only [total]
    rcases fighter_rate f b with k | k
    · have := ih (by simpa [k.1] using h)
      rw [k.2]; constructor <;> grind
    · constructor <;> grind

theorem killTime_more (u : Fighter) {army : List Fighter} {b : Body} (h : army.any (·.canHit b) = true) :
    killTime (u :: army) b ≤ killTime army b := by
  obtain ⟨p1, p2⟩ := army_rate_pos h
  obtain ⟨n1, n2⟩ := fighter_rate_nonneg u b
  have h1 := div_antitone b.shield_nonneg p1 (b := total (fun f => (f.rate b).shield) (u :: army)) (by simp only [total]; grind)
  have h2 := div_antitone (Rat.le_of_lt b.life_pos) p2 (b := total (fun f => (f.rate b).life) (u :: army)) (by simp only [total]; grind)
  unfold killTime; grind

theorem total_le_of_mem {α : Type} (f g : α → Rat) (l : List α) (h : ∀ a ∈ l, f a ≤ g a) : total f l ≤ total g l := by
  induction l with
  | nil => exact Rat.le_refl
  | cons a rest ih =>
    simp only [total]
    have h1 := h a (by simp)
    have h2 := ih fun x m => h x (by simp [m])
    grind

/-- No enemy becomes a threat only because `u` is there. -/
def NoNewThreat (u : Fighter) (ours enemies : List Fighter) : Prop :=
  ∀ e ∈ enemies, e.canHit u.body = true → ∃ f ∈ ours, e.canHit f.body = true

/-- However strong or weak `u` is, the enemies never need less time once it joins. -/
theorem joining_enemies_not_faster (u : Fighter) {ours ours' : List Fighter} (enemies : List Fighter)
    (joined : ours'.Perm (u :: ours)) :
    NoLater (forecast ⟨ours, enemies⟩).enemies (forecast ⟨ours', enemies⟩).enemies := by
  change NoLater (clearTime enemies ours) (clearTime enemies ours')
  rw [clearTime_targets_perm enemies joined, clearTime]
  split
  · rename_i h
    rw [armyRate_eq]
    split
    · rename_i r time h1 h2
      split at h1
      · rename_i c
        have := killTime_nonneg enemies u.body
        unfold killTime at this
        cases h1
        rw [h2]
        change time ≤ _
        grind
      · cases h1
    · cases clearTime enemies ours <;> trivial
  · exact NoLater.refl _

/-- Our army never needs more time once `u` joins, as long as that turns no enemy into a threat. -/
theorem joining_ours_not_slower (u : Fighter) {ours ours' enemies : List Fighter}
    (joined : ours'.Perm (u :: ours)) (h : NoNewThreat u ours enemies) :
    NoLater (forecast ⟨ours', enemies⟩).ours (forecast ⟨ours, enemies⟩).ours := by
  change NoLater (clearTime ours' enemies) (clearTime ours enemies)
  have same : threats (u :: ours) enemies = threats ours enemies := by
    unfold threats
    refine List.filter_congr fun e m => ?_
    unfold Fighter.threatens
    rw [List.any_cons]
    cases c : e.canHit u.body
    · simp
    · obtain ⟨f, m', c'⟩ := h e m c
      rw [Bool.true_or]; exact (List.any_eq_true.mpr ⟨f, m', c'⟩).symm
  rw [clearTime_army_perm joined, clearTime_eq, clearTime_eq, same]
  by_cases c : (threats ours enemies).all (fun t => ours.any (·.canHit t.body)) = true
  · have c' : (threats ours enemies).all (fun t => (u :: ours).any (·.canHit t.body)) = true := by
      rw [List.all_eq_true] at *
      intro t m; rw [List.any_cons, c t m, Bool.or_true]
    simp only [c, c', ite_true]
    rw [List.all_eq_true] at c
    exact total_le_of_mem _ _ _ fun t m => killTime_more u (c t m)
  · simp only [c]
    generalize (if (threats ours enemies).all (fun t => (u :: ours).any (·.canHit t.body)) = true then _ else _ : Option Rat) = x
    cases x <;> trivial

/-- A unit already stands on each layer that `u` is on. -/
def LayersTaken (u : Fighter) (ours : List Fighter) : Prop :=
  (u.body.layer.onGround = true → ∃ f ∈ ours, f.body.layer.onGround = true) ∧
    (u.body.layer.inAir = true → ∃ f ∈ ours, f.body.layer.inAir = true)

theorem noNewThreat_of_layersTaken {u : Fighter} {ours : List Fighter} (enemies : List Fighter)
    (h : LayersTaken u ours) : NoNewThreat u ours enemies := by
  intro e _ c
  obtain ⟨w, m, r⟩ := List.any_eq_true.mp c
  have found : (∃ f ∈ ours, w.reach.hits f.body.layer = true) → ∃ f ∈ ours, e.canHit f.body = true :=
    fun ⟨f, n, r'⟩ => ⟨f, n, List.any_eq_true.mpr ⟨w, m, r'⟩⟩
  apply found
  obtain ⟨ground, air⟩ := h
  cases hw : w.reach with
  | ground => rw [hw] at r; exact ground r
  | air => rw [hw] at r; exact air r
  | any =>
    cases hl : u.body.layer with
    | ground => obtain ⟨f, n, _⟩ := ground (by rw [hl]; rfl); exact ⟨f, n, rfl⟩
    | air => obtain ⟨f, n, _⟩ := air (by rw [hl]; rfl); exact ⟨f, n, rfl⟩
    | both => obtain ⟨f, n, _⟩ := ground (by rw [hl]; rfl); exact ⟨f, n, rfl⟩

theorem joining_same_layer_not_slower (u : Fighter) {ours ours' : List Fighter} (enemies : List Fighter)
    (joined : ours'.Perm (u :: ours)) (h : LayersTaken u ours) :
    NoLater (forecast ⟨ours', enemies⟩).ours (forecast ⟨ours, enemies⟩).ours :=
  joining_ours_not_slower u joined (noNewThreat_of_layersTaken enemies h)

/-- Seen from the other side the two times change places. -/
theorem forecast_swap (b : Battle) :
    forecast ⟨b.enemies, b.ours⟩ = ⟨(forecast b).enemies, (forecast b).ours⟩ := rfl

end CombatPower
