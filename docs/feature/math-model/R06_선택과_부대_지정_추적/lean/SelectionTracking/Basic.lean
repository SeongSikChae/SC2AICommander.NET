namespace SelectionTracking

abbrev Ascending (tags : List Nat) : Prop := tags.Pairwise (· < ·)

/-- Which positions of a list an event takes out. Positions count from 0. -/
inductive Removal where
  | drop (positions : List Nat)
  | keep (positions : List Nat)

def Removal.positions : Removal → List Nat
  | .drop positions => positions
  | .keep positions => positions

def Removal.retains : Removal → Nat → Bool
  | .drop positions, position => !positions.contains position
  | .keep positions, position => positions.contains position

/-- The tags of a list that stay after a removal. -/
def remaining (removal : Removal) (tags : List Nat) : List Nat :=
  (tags.zipIdx.filter fun entry => removal.retains entry.2).map (·.1)

inductive Event where
  | select (removal : Removal) (added : List Nat)
  | set (group : Fin 10)
  | append (group : Fin 10) (removal : Removal)
  | recall (group : Fin 10) (removal : Removal)
  | clear (group : Fin 10)
  | setAndSteal (group : Fin 10)
  | appendAndSteal (group : Fin 10) (removal : Removal)

/-- The current selection and the ten control groups. -/
structure Board where
  selection : List Nat
  groups : Vector (List Nat) 10
  deriving DecidableEq

def Board.empty : Board := ⟨[], Vector.replicate 10 []⟩

def insertTag (tag : Nat) : List Nat → List Nat
  | [] => [tag]
  | head :: rest =>
    if tag < head then tag :: head :: rest
    else if tag = head then head :: rest
    else head :: insertTag tag rest

/-- The same tags in increasing order, each once. -/
def ordered (tags : List Nat) : List Nat := tags.foldr insertTag []

theorem mem_insertTag (tag x : Nat) (tags : List Nat) :
    x ∈ insertTag tag tags ↔ x = tag ∨ x ∈ tags := by
  induction tags with
  | nil => simp [insertTag]
  | cons head rest ih =>
    unfold insertTag
    split
    · simp
    · split
      · rename_i h; subst h; simp
      · simp only [List.mem_cons, ih]
        constructor
        · rintro (h | h | h) <;> simp [h]
        · rintro (h | h | h) <;> simp [h]

theorem ascending_insertTag (tag : Nat) (tags : List Nat) (h : Ascending tags) :
    Ascending (insertTag tag tags) := by
  induction tags with
  | nil => simp [insertTag]
  | cons head rest ih =>
    have hc := List.pairwise_cons.mp h
    unfold insertTag
    split
    · rename_i hlt
      refine List.pairwise_cons.mpr ⟨fun x hx => ?_, h⟩
      rcases List.mem_cons.mp hx with rfl | hx
      · exact hlt
      · exact Nat.lt_trans hlt (hc.1 x hx)
    · split
      · exact h
      · refine List.pairwise_cons.mpr ⟨fun x hx => ?_, ih hc.2⟩
        rcases (mem_insertTag tag x rest).mp hx with rfl | hx
        · omega
        · exact hc.1 x hx

theorem mem_ordered (x : Nat) (tags : List Nat) : x ∈ ordered tags ↔ x ∈ tags := by
  induction tags with
  | nil => simp [ordered]
  | cons head rest ih =>
    rw [ordered, List.foldr_cons, mem_insertTag, List.mem_cons]
    exact or_congr_right ih

theorem ascending_ordered (tags : List Nat) : Ascending (ordered tags) := by
  induction tags with
  | nil => exact List.Pairwise.nil
  | cons head rest ih => exact ascending_insertTag _ _ ih

theorem ascending_ext (a b : List Nat) (ha : Ascending a) (hb : Ascending b)
    (h : ∀ x, x ∈ a ↔ x ∈ b) : a = b := by
  induction a generalizing b with
  | nil =>
    cases b with
    | nil => rfl
    | cons y b => exact absurd ((h y).mpr (List.mem_cons_self ..)) (by simp)
  | cons x a ih =>
    cases b with
    | nil => exact absurd ((h x).mp (List.mem_cons_self ..)) (by simp)
    | cons y b =>
      have hxa := List.pairwise_cons.mp ha
      have hyb := List.pairwise_cons.mp hb
      have hxy : x = y := by
        rcases List.mem_cons.mp ((h x).mp (List.mem_cons_self ..)) with h1 | h1
        · exact h1
        · rcases List.mem_cons.mp ((h y).mpr (List.mem_cons_self ..)) with h2 | h2
          · exact h2.symm
          · have := hyb.1 x h1; have := hxa.1 y h2; omega
      subst hxy
      congr 1
      refine ih b hxa.2 hyb.2 fun t => ⟨fun ht => ?_, fun ht => ?_⟩
      · rcases List.mem_cons.mp ((h t).mp (List.mem_cons_of_mem _ ht)) with rfl | h1
        · exact absurd (hxa.1 t ht) (Nat.lt_irrefl t)
        · exact h1
      · rcases List.mem_cons.mp ((h t).mpr (List.mem_cons_of_mem _ ht)) with rfl | h1
        · exact absurd (hyb.1 t ht) (Nat.lt_irrefl t)
        · exact h1

theorem ascending_remaining (removal : Removal) (tags : List Nat) (h : Ascending tags) :
    Ascending (remaining removal tags) := by
  have hs : (remaining removal tags).Sublist tags := by
    have := (List.filter_sublist (l := tags.zipIdx) (p := fun entry => removal.retains entry.2)).map (·.1)
    simpa [remaining] using this
  exact h.sublist hs

end SelectionTracking
