import BuildingPlacement.TownHall

namespace BuildingPlacement

/-- The cells that can be built on and the resources, one list per group. -/
structure Field where
  buildable : Grid
  groups : List (List Resource)

def townHallAt (x y : Nat) : TownHall := ⟨2 * x + 1, 2 * y + 1, by omega⟩

/-- Every place in the grid where a town hall fits and is not too close to a resource of any group. -/
def candidates (f : Field) : List TownHall :=
  let resources := f.groups.flatten
  let places := (List.range f.buildable.height).flatMap fun y =>
    (List.range f.buildable.width).map fun x => townHallAt x y
  places.filter fun t => f.buildable.holdsAll t.footprint && resources.all fun r => !t.blockedBy r

theorem mem_candidates (f : Field) (t : TownHall) :
    t ∈ candidates f ↔
      (∀ c, t.footprint.Covers c → f.buildable.holds c = true) ∧
        ∀ group ∈ f.groups, ∀ r ∈ group, ¬ t.TooClose r := by
  simp only [candidates, List.mem_filter, List.mem_flatMap, List.mem_map, List.mem_range, Bool.and_eq_true,
    Grid.holdsAll_iff, List.all_eq_true, List.mem_flatten, Bool.not_eq_true', ← blockedBy_iff, Bool.not_eq_true]
  constructor
  · rintro ⟨_, fits, clear⟩
    exact ⟨fits, fun group inField r inGroup => clear r ⟨group, inField, inGroup⟩⟩
  · rintro ⟨fits, clear⟩
    refine ⟨?_, fits, fun r ⟨group, inField, inGroup⟩ => clear group inField r inGroup⟩
    have aligned := t.aligned
    have inside := Grid.inside_of_holds (fits ⟨t.x / 2, t.y / 2⟩ (by
      simp only [Footprint.Covers, TownHall.footprint]; omega))
    simp only at inside
    refine ⟨(t.y / 2).toNat, by omega, (t.x / 2).toNat, by omega, ?_⟩
    obtain ⟨x, y, _⟩ := t
    simp only [townHallAt, TownHall.mk.injEq] at *
    omega

/-- The sum over the group of the squared distances between centers, in quarters of a square cell. -/
def spread (group : List Resource) (t : TownHall) : Int :=
  group.foldl (fun sum r => sum + ((t.x - r.x) * (t.x - r.x) + (t.y - r.y) * (t.y - r.y))) 0

/-- Whether `t` is chosen over `other`: the smaller spread, then the smaller `y`, then the smaller `x`. -/
def Precedes (group : List Resource) (t other : TownHall) : Prop :=
  spread group t < spread group other ∨
    spread group t = spread group other ∧ (t.y < other.y ∨ t.y = other.y ∧ t.x ≤ other.x)

instance (group : List Resource) (t other : TownHall) : Decidable (Precedes group t other) := by
  unfold Precedes; infer_instance

def IsChoice (places : List TownHall) (group : List Resource) : Option TownHall → Prop
  | none => places = []
  | some t => t ∈ places ∧ ∀ other ∈ places, Precedes group t other

/-- `List.all` keeps the stack flat however many places there are. -/
instance (places : List TownHall) (group : List Resource) :
    (out : Option TownHall) → Decidable (IsChoice places group out)
  | none => by unfold IsChoice; infer_instance
  | some t =>
    decidable_of_iff ((places.contains t && places.all fun other => Precedes group t other) = true) (by
      simp [IsChoice])

def AreChoices (places : List TownHall) : List (List Resource) → List (Option TownHall) → Prop
  | [], [] => True
  | [], _ :: _ => False
  | _ :: _, [] => False
  | group :: groups, out :: outs => IsChoice places group out ∧ AreChoices places groups outs

def decideAreChoices (places : List TownHall) :
    (groups : List (List Resource)) → (outs : List (Option TownHall)) → Decidable (AreChoices places groups outs)
  | [], [] => isTrue trivial
  | [], _ :: _ => isFalse id
  | _ :: _, [] => isFalse id
  | group :: groups, out :: outs =>
    have := decideAreChoices places groups outs
    inferInstanceAs (Decidable (IsChoice places group out ∧ AreChoices places groups outs))

/-- One place per group, in the order of the groups; `none` when there is no candidate. -/
def AreExpansions (f : Field) (outs : List (Option TownHall)) : Prop := AreChoices (candidates f) f.groups outs

instance (f : Field) (outs : List (Option TownHall)) : Decidable (AreExpansions f outs) :=
  decideAreChoices (candidates f) f.groups outs

def choose (group : List Resource) : List TownHall → Option TownHall
  | [] => none
  | t :: rest => some (rest.foldl (fun best other => if Precedes group best other then best else other) t)

def expansions (f : Field) : List (Option TownHall) :=
  let places := candidates f
  f.groups.map fun group => choose group places

theorem Precedes.refl (group : List Resource) (t : TownHall) : Precedes group t t := by
  unfold Precedes; omega

theorem Precedes.trans {group : List Resource} {a b c : TownHall}
    (ab : Precedes group a b) (bc : Precedes group b c) : Precedes group a c := by
  unfold Precedes at *; omega

theorem Precedes.of_not {group : List Resource} {a b : TownHall} (h : ¬ Precedes group a b) :
    Precedes group b a := by
  unfold Precedes at *; omega

theorem foldl_precedes (group : List Resource) (rest : List TownHall) (t : TownHall) :
    let best := rest.foldl (fun best other => if Precedes group best other then best else other) t
    best ∈ t :: rest ∧ ∀ other ∈ t :: rest, Precedes group best other := by
  induction rest generalizing t with
  | nil => simp [Precedes.refl]
  | cons head rest ih =>
    simp only [List.foldl_cons]
    by_cases keep : Precedes group t head
    · obtain ⟨member, first⟩ := ih t
      simp only [keep, ite_true]
      refine ⟨?_, fun other h => ?_⟩
      · rcases List.mem_cons.mp member with same | later
        · rw [same]; exact List.mem_cons_self
        · exact List.mem_cons_of_mem _ (List.mem_cons_of_mem _ later)
      · rcases List.mem_cons.mp h with rfl | h
        · exact first _ List.mem_cons_self
        · rcases List.mem_cons.mp h with rfl | h
          · exact (first t List.mem_cons_self).trans keep
          · exact first _ (List.mem_cons_of_mem _ h)
    · obtain ⟨member, first⟩ := ih head
      simp only [keep, ite_false]
      refine ⟨List.mem_cons_of_mem _ member, fun other h => ?_⟩
      rcases List.mem_cons.mp h with rfl | h
      · exact (first head List.mem_cons_self).trans (Precedes.of_not keep)
      · exact first _ h

theorem isChoice_choose (places : List TownHall) (group : List Resource) :
    IsChoice places group (choose group places) := by
  cases places with
  | nil => rfl
  | cons t rest => exact foldl_precedes group rest t

theorem areExpansions_expansions (f : Field) : AreExpansions f (expansions f) := by
  unfold AreExpansions expansions
  generalize candidates f = places
  simp only
  induction f.groups with
  | nil => trivial
  | cons group groups ih => exact ⟨isChoice_choose places group, ih⟩

end BuildingPlacement

open BuildingPlacement in
theorem «R04-R6» : ∀ f : Field, AreExpansions f (expansions f) := areExpansions_expansions
