import SelectionTracking.Basic

namespace SelectionTracking

/-- The current selection after one event. -/
def selectionAfter (board : Board) : Event → List Nat
  | .select removal added => ordered (remaining removal board.selection ++ added)
  | .set _ => board.selection
  | .append _ _ => board.selection
  | .recall group removal => remaining removal board.groups[group]
  | .clear _ => board.selection
  | .setAndSteal _ => board.selection
  | .appendAndSteal _ _ => board.selection

/-- Control group `group` after one event. -/
def groupAfter (board : Board) (group : Fin 10) : Event → List Nat
  | .select _ _ => board.groups[group]
  | .set named => if named = group then board.selection else board.groups[group]
  | .append named removal =>
    if named = group then ordered (remaining removal board.groups[group] ++ board.selection)
    else board.groups[group]
  | .recall _ _ => board.groups[group]
  | .clear named => if named = group then [] else board.groups[group]
  | .setAndSteal named => if named = group then board.selection else board.groups[group]
  | .appendAndSteal named removal =>
    if named = group then ordered (remaining removal board.groups[group] ++ board.selection)
    else board.groups[group]

def after (board : Board) (event : Event) : Board :=
  ⟨selectionAfter board event, Vector.ofFn fun group => groupAfter board group event⟩

/-- The board after all events, starting from an empty one. -/
def boardAfter (events : List Event) : Board := events.foldl after Board.empty

def IsBoard (events : List Event) (out : Board) : Prop := out = boardAfter events

instance (events : List Event) (out : Board) : Decidable (IsBoard events out) := by
  unfold IsBoard; infer_instance

def addTags (tags added : List Nat) : List Nat := added.foldl (fun tags tag => insertTag tag tags) tags

def appendTo (board : Board) (group : Fin 10) (removal : Removal) : Board :=
  { board with
    groups := board.groups.set group (addTags (remaining removal board.groups[group]) board.selection) }

def apply (board : Board) : Event → Board
  | .select removal added =>
    { board with selection := addTags (remaining removal board.selection) added }
  | .set group => { board with groups := board.groups.set group board.selection }
  | .append group removal => appendTo board group removal
  | .recall group removal => { board with selection := remaining removal board.groups[group] }
  | .clear group => { board with groups := board.groups.set group [] }
  | .setAndSteal group => { board with groups := board.groups.set group board.selection }
  | .appendAndSteal group removal => appendTo board group removal

def track (events : List Event) : Board := events.foldl apply Board.empty

theorem mem_addTags (tags added : List Nat) (x : Nat) :
    x ∈ addTags tags added ↔ x ∈ tags ∨ x ∈ added := by
  induction added generalizing tags with
  | nil => simp [addTags]
  | cons tag rest ih =>
    rw [addTags, List.foldl_cons]
    refine (ih (insertTag tag tags)).trans ?_
    rw [mem_insertTag, List.mem_cons]
    constructor
    · rintro ((h | h) | h) <;> simp [h]
    · rintro (h | h | h) <;> simp [h]

theorem ascending_addTags (tags added : List Nat) (h : Ascending tags) :
    Ascending (addTags tags added) := by
  induction added generalizing tags with
  | nil => exact h
  | cons tag rest ih => exact ih _ (ascending_insertTag tag tags h)

theorem addTags_eq (tags added : List Nat) (h : Ascending tags) :
    addTags tags added = ordered (tags ++ added) :=
  ascending_ext _ _ (ascending_addTags tags added h) (ascending_ordered _) fun x => by
    rw [mem_addTags, mem_ordered, List.mem_append]

/-- Every list of the board is in increasing tag order. -/
def Board.Ordered (board : Board) : Prop :=
  Ascending board.selection ∧ ∀ group : Fin 10, Ascending board.groups[group]

theorem ordered_empty : Board.empty.Ordered :=
  ⟨List.Pairwise.nil, fun group => by simp [Board.empty]⟩

theorem ordered_after (board : Board) (event : Event) (h : board.Ordered) :
    (after board event).Ordered := by
  refine ⟨?_, fun group => ?_⟩
  · cases event <;> simp only [after, selectionAfter]
    case select => exact ascending_ordered _
    case «recall» => exact ascending_remaining _ _ (h.2 _)
    all_goals exact h.1
  · have hg : (after board event).groups[group] = groupAfter board group event := by
      simp [after]
    rw [hg]
    cases event <;> simp only [groupAfter]
    case select => exact h.2 _
    case «recall» => exact h.2 _
    all_goals split
    all_goals first
      | exact h.1
      | exact h.2 _
      | exact ascending_ordered _
      | exact List.Pairwise.nil

theorem board_ext (a b : Board) (hs : a.selection = b.selection)
    (hg : ∀ group : Fin 10, a.groups[group] = b.groups[group]) : a = b := by
  cases a; cases b
  simp only [Board.mk.injEq]
  exact ⟨hs, Vector.ext fun i hi => hg ⟨i, hi⟩⟩

theorem getElem_set_group (groups : Vector (List Nat) 10) (named group : Fin 10) (tags : List Nat) :
    (groups.set named tags)[group] = if named = group then tags else groups[group] := by
  simp [Vector.getElem_set, Fin.ext_iff]

theorem apply_eq_after (board : Board) (event : Event) (h : board.Ordered) :
    apply board event = after board event := by
  have hs := addTags_eq
  refine board_ext _ _ ?_ fun group => ?_
  · cases event <;> simp only [apply, after, appendTo, selectionAfter]
    exact hs _ _ (ascending_remaining _ _ h.1)
  · have hg : (after board event).groups[group] = groupAfter board group event := by
      simp [after]
    rw [hg]
    cases event <;> simp only [apply, appendTo, groupAfter, getElem_set_group]
    all_goals
      split
      · rename_i heq
        subst heq
        exact hs _ _ (ascending_remaining _ _ (h.2 _))
      · rfl

theorem foldl_apply_eq (events : List Event) (board : Board) (h : board.Ordered) :
    events.foldl apply board = events.foldl after board := by
  induction events generalizing board with
  | nil => rfl
  | cons event rest ih =>
    rw [List.foldl_cons, List.foldl_cons, apply_eq_after board event h]
    exact ih _ (ordered_after board event h)

theorem ordered_boardAfter (events : List Event) : (boardAfter events).Ordered := by
  have : ∀ (events : List Event) (board : Board), board.Ordered →
      (events.foldl after board).Ordered := by
    intro events
    induction events with
    | nil => exact fun _ h => h
    | cons event rest ih => exact fun board h => ih _ (ordered_after board event h)
  exact this events _ ordered_empty

theorem boardAfter_append (events : List Event) (event : Event) :
    boardAfter (events ++ [event]) = after (boardAfter events) event := by
  simp [boardAfter]

theorem apply_boardAfter (events : List Event) (event : Event) :
    apply (boardAfter events) event = boardAfter (events ++ [event]) := by
  rw [boardAfter_append, apply_eq_after _ _ (ordered_boardAfter events)]

end SelectionTracking

open SelectionTracking in
theorem «R06-R1» : ∀ events : List Event, IsBoard events (track events) :=
  fun events => foldl_apply_eq events _ ordered_empty
