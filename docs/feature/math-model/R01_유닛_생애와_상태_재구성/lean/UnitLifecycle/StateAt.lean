import UnitLifecycle.Basic

namespace UnitLifecycle

def Query.reached (q : Query) : List Event := q.events.filter (·.loop ≤ q.loop)

def find (units : List LiveUnit) (tag : Nat) : Option LiveUnit := units.find? (·.tag == tag)

def put (u : LiveUnit) : List LiveUnit → List LiveUnit
  | [] => [u]
  | v :: rest =>
    if u.tag < v.tag then u :: v :: rest
    else if u.tag = v.tag then u :: rest
    else v :: put u rest

def advance (units : List LiveUnit) (e : Event) : List LiveUnit :=
  match step e.tag (find units e.tag) e.change with
  | some u => put u units
  | none => units.filter (·.tag != e.tag)

def stateAt (q : Query) : List LiveUnit := q.reached.foldl advance []

/-- `out` holds exactly the units that are live after the events up to the asked loop. -/
def IsStateAt (q : Query) (out : List LiveUnit) : Prop :=
  Ascending (out.map (·.tag)) ∧
  (∀ u ∈ out, life q.reached u.tag = some u) ∧
  (∀ e ∈ q.reached, ∀ u ∈ life q.reached e.tag, u ∈ out)

instance (q : Query) (out : List LiveUnit) : Decidable (IsStateAt q out) := by
  unfold IsStateAt; infer_instance

theorem find_put (u : LiveUnit) (units : List LiveUnit) (t : Nat) :
    find (put u units) t = if u.tag = t then some u else find units t := by
  induction units with
  | nil => by_cases h : u.tag = t <;> simp [put, find, h]
  | cons v rest ih =>
    unfold find at ih ⊢
    unfold put
    split
    · by_cases h : u.tag = t <;> simp [h]
    · split
      · by_cases h : u.tag = t
        · simp [h]
        · have : v.tag ≠ t := by omega
          simp [h, this]
      · by_cases h : v.tag = t
        · have : u.tag ≠ t := by omega
          simp [h, this]
        · simp [h, ih]

theorem find_filter (units : List LiveUnit) (r t : Nat) :
    find (units.filter (·.tag != r)) t = if r = t then none else find units t := by
  unfold find
  induction units with
  | nil => simp
  | cons v rest ih =>
    by_cases hv : v.tag = r <;> by_cases ht : r = t <;> by_cases hvt : v.tag = t <;> simp_all

theorem mem_put (u : LiveUnit) (units : List LiveUnit) (x : LiveUnit) (h : x ∈ put u units) :
    x = u ∨ x ∈ units := by
  induction units with
  | nil => simpa [put] using h
  | cons v rest ih =>
    unfold put at h
    split at h
    · simpa using h
    · split at h
      · rcases List.mem_cons.mp h with h | h <;> simp [h]
      · rcases List.mem_cons.mp h with h | h
        · simp [h]
        · rcases ih h with h | h <;> simp [h]

theorem ascending_put (u : LiveUnit) (units : List LiveUnit) (h : Ascending (units.map (·.tag))) :
    Ascending ((put u units).map (·.tag)) := by
  rw [Ascending, List.pairwise_map] at h ⊢
  induction units with
  | nil => simp [put]
  | cons v rest ih =>
    rw [List.pairwise_cons] at h
    unfold put
    split
    · rename_i h1
      refine List.pairwise_cons.mpr ⟨?_, List.pairwise_cons.mpr h⟩
      intro x hx
      rcases List.mem_cons.mp hx with rfl | hx
      · exact h1
      · exact Nat.lt_trans h1 (h.1 x hx)
    · split
      · rename_i h2
        exact List.pairwise_cons.mpr ⟨fun x hx => h2 ▸ h.1 x hx, h.2⟩
      · refine List.pairwise_cons.mpr ⟨?_, ih h.2⟩
        intro x hx
        rcases mem_put u rest x hx with rfl | hx
        · omega
        · exact h.1 x hx

theorem tag_find (units : List LiveUnit) (t : Nat) : ∀ u ∈ find units t, u.tag = t := by
  intro u hu
  simpa using List.find?_some hu

theorem tag_step (t : Nat) (s : Option LiveUnit) (c : Change) (hs : ∀ u ∈ s, u.tag = t) :
    ∀ u ∈ step t s c, u.tag = t := by
  intro u hu
  unfold step at hu
  split at hu
  · cases s with
    | none => cases c <;> simp [apply] at hu <;> simp [← hu]
    | some w =>
      have := hs w rfl
      cases c <;> simp [apply] at hu <;> simp [← hu, this]
  · exact hs u hu

theorem find_advance (units : List LiveUnit) (e : Event) (t : Nat) :
    find (advance units e) t = if e.tag = t then step t (find units t) e.change else find units t := by
  unfold advance
  split
  · rename_i u hu
    rw [find_put, tag_step e.tag _ e.change (tag_find units e.tag) u hu]
    by_cases h : e.tag = t
    · subst h; simp [hu]
    · simp [h]
  · rename_i hu
    rw [find_filter]
    by_cases h : e.tag = t
    · subst h; simp [hu]
    · simp [h]

theorem ascending_advance (units : List LiveUnit) (e : Event) (h : Ascending (units.map (·.tag))) :
    Ascending ((advance units e).map (·.tag)) := by
  unfold advance
  split
  · exact ascending_put _ _ h
  · rw [Ascending, List.pairwise_map] at h ⊢
    exact h.filter _

theorem ascending_foldl (events : List Event) (units : List LiveUnit)
    (h : Ascending (units.map (·.tag))) : Ascending ((events.foldl advance units).map (·.tag)) := by
  induction events generalizing units with
  | nil => simpa using h
  | cons e rest ih => exact ih _ (ascending_advance units e h)

theorem find_foldl (events : List Event) (units : List LiveUnit) (t : Nat) :
    find (events.foldl advance units) t =
      ((events.filter (·.tag == t)).map (·.change)).foldl (step t) (find units t) := by
  induction events generalizing units with
  | nil => simp
  | cons e rest ih =>
    rw [List.foldl_cons, ih, find_advance]
    by_cases h : e.tag = t <;> simp [h]

theorem find_of_mem (units : List LiveUnit) (h : Ascending (units.map (·.tag))) (u : LiveUnit)
    (hu : u ∈ units) : find units u.tag = some u := by
  rw [Ascending, List.pairwise_map] at h
  unfold find
  induction units with
  | nil => simp at hu
  | cons v rest ih =>
    rw [List.pairwise_cons] at h
    rcases List.mem_cons.mp hu with rfl | hu
    · simp
    · have : v.tag ≠ u.tag := by have := h.1 u hu; omega
      simp [this, ih h.2 hu]

theorem find_stateAt (q : Query) (t : Nat) : find (stateAt q) t = life q.reached t := by
  rw [stateAt, find_foldl]; rfl

end UnitLifecycle

open UnitLifecycle in
theorem «R01-R1» : ∀ q : Query, IsStateAt q (stateAt q) := by
  intro q
  have h : Ascending ((stateAt q).map (·.tag)) := ascending_foldl _ _ List.Pairwise.nil
  refine ⟨h, fun u hu => ?_, fun e _ u hu => ?_⟩
  · rw [← find_stateAt]; exact find_of_mem _ h u hu
  · rw [← find_stateAt] at hu
    exact List.mem_of_find?_eq_some hu
