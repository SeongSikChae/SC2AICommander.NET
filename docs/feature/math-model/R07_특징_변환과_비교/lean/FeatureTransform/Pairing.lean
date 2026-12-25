namespace FeatureTransform

structure Action where
  loop : Nat
  number : Nat
  deriving DecidableEq

/-- `events` has the loop of each piece of data that builds the input, and `last` is the last loop of
the game. -/
structure Recording where
  events : List Nat
  actions : List Action
  samples : List Nat
  horizon : Nat
  last : Nat
  events_ordered : events.Pairwise (· ≤ ·)
  actions_ordered : (actions.map (·.loop)).Pairwise (· ≤ ·)
  horizon_pos : 0 < horizon

/-- One sample with the number of events, from the first, that built its input. -/
structure Pair where
  sample : Nat
  applied : Nat
  answer : Option Action

def Recording.window (r : Recording) (sample : Nat) : List Action :=
  r.actions.filter fun a => sample < a.loop ∧ a.loop ≤ sample + r.horizon

/-- The input has every event up to the sample and nothing that the answer or a later loop left. -/
def Recording.IsPairOf (r : Recording) (p : Pair) : Prop :=
  p.applied ≤ r.events.length ∧
  (∀ e ∈ r.events.take p.applied, e ≤ p.sample) ∧ (∀ e ∈ r.events.drop p.applied, p.sample < e) ∧
  p.answer = (r.window p.sample).head? ∧
  ∀ a ∈ p.answer, p.sample < a.loop ∧ ∀ e ∈ r.events.take p.applied, e < a.loop

instance (r : Recording) (p : Pair) : Decidable (r.IsPairOf p) := by
  unfold Recording.IsPairOf; infer_instance

def IsPaired (r : Recording) (out : List Pair) : Prop :=
  out.map (·.sample) = r.samples.filter (· + r.horizon ≤ r.last) ∧ ∀ p ∈ out, r.IsPairOf p

instance (r : Recording) (out : List Pair) : Decidable (IsPaired r out) := by
  unfold IsPaired; infer_instance

def pairs (r : Recording) : List Pair :=
  (r.samples.filter (· + r.horizon ≤ r.last)).map fun t =>
    ⟨t, (r.events.takeWhile (· ≤ t)).length,
      r.actions.find? fun a => t < a.loop ∧ a.loop ≤ t + r.horizon⟩

theorem take_takeWhile (events : List Nat) (t : Nat) :
    events.take (events.takeWhile (· ≤ t)).length = events.takeWhile (· ≤ t) := by
  induction events with
  | nil => rfl
  | cons e rest ih => by_cases h : e ≤ t <;> simp [h, ih]

theorem drop_takeWhile (events : List Nat) (ordered : events.Pairwise (· ≤ ·)) (t : Nat) :
    ∀ e ∈ events.drop (events.takeWhile (· ≤ t)).length, t < e := by
  induction events with
  | nil => simp
  | cons e rest ih =>
    rw [List.pairwise_cons] at ordered
    by_cases h : e ≤ t
    · simpa [h] using ih ordered.2
    · simp only [List.takeWhile_cons, h, decide_false, Bool.false_eq_true, ite_false,
        List.length_nil, List.drop_zero, List.mem_cons]
      rintro x (rfl | hx)
      · omega
      · have := ordered.1 x hx; omega

end FeatureTransform

open FeatureTransform in
theorem «R07-R6» : ∀ r : Recording, IsPaired r (pairs r) := by
  intro r
  constructor
  · simp [pairs, Function.comp_def]
  · intro p hp
    simp only [pairs, List.mem_map] at hp
    obtain ⟨t, _, rfl⟩ := hp
    have early : ∀ e ∈ r.events.take (r.events.takeWhile (· ≤ t)).length, e ≤ t := by
      rw [take_takeWhile]
      intro e he
      simpa using List.all_eq_true.mp (List.all_takeWhile (p := (· ≤ t))) e he
    refine ⟨(List.takeWhile_sublist _).length_le, early, drop_takeWhile _ r.events_ordered t, ?_, ?_⟩
    · simp [Recording.window, List.head?_filter]
    · intro a ha
      have := List.find?_some ha
      simp only [decide_eq_true_eq] at this
      exact ⟨this.1, fun e he => Nat.lt_of_le_of_lt (early e he) this.1⟩
