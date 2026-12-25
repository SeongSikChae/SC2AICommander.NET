namespace FeatureTransform

inductive Part where
  | training | validation | test

instance (a b : Part) : Decidable (a = b) := by
  cases a <;> cases b <;> first | exact isTrue rfl | exact isFalse nofun

/-- The number of every replay and the shares of the three parts. -/
structure Collection where
  training : Nat
  validation : Nat
  test : Nat
  numbers : List Nat
  shared : 0 < training + validation + test

def Collection.part (c : Collection) (number : Nat) : Part :=
  let place := number % (c.training + c.validation + c.test)
  if place < c.training then .training
  else if place < c.training + c.validation then .validation
  else .test

/-- Places in the list of replays, from 0. -/
structure Split where
  training : List Nat
  validation : List Nat
  test : List Nat

def Collection.InPart (c : Collection) (part : Part) (place : Nat) : Prop :=
  (c.numbers[place]?).map c.part = some part

instance (c : Collection) (part : Part) (place : Nat) : Decidable (c.InPart part place) := by
  unfold Collection.InPart; infer_instance

def IsSplit (c : Collection) (out : Split) : Prop :=
  (out.training ++ out.validation ++ out.test).Perm (List.range c.numbers.length) ∧
  (∀ i ∈ out.training, c.InPart .training i) ∧ (∀ i ∈ out.validation, c.InPart .validation i) ∧
  ∀ i ∈ out.test, c.InPart .test i

instance (c : Collection) (out : Split) : Decidable (IsSplit c out) := by
  unfold IsSplit; infer_instance

def split (c : Collection) : Split :=
  let places (part : Part) := (List.range c.numbers.length).filter fun i => c.InPart part i
  ⟨places .training, places .validation, places .test⟩

theorem perm_of_parts (choose : Nat → Part) (p q s : Nat → Bool) (places : List Nat)
    (hp : ∀ i ∈ places, p i = decide (choose i = .training))
    (hq : ∀ i ∈ places, q i = decide (choose i = .validation))
    (hs : ∀ i ∈ places, s i = decide (choose i = .test)) :
    (places.filter p ++ places.filter q ++ places.filter s).Perm places := by
  induction places with
  | nil => simp
  | cons i rest ih =>
    have ih := ih (fun j hj => hp j (List.mem_cons_of_mem _ hj))
      (fun j hj => hq j (List.mem_cons_of_mem _ hj)) (fun j hj => hs j (List.mem_cons_of_mem _ hj))
    have hp := hp i List.mem_cons_self
    have hq := hq i List.mem_cons_self
    have hs := hs i List.mem_cons_self
    cases h : choose i <;> simp only [h] at hp hq hs <;>
      simp only [List.filter_cons, hp, hq, hs] <;> simp
    · simpa using ih
    · exact List.perm_middle.trans (by simpa using ih)
    · rw [← List.append_assoc]
      exact List.perm_middle.trans (by simpa using ih)

end FeatureTransform

open FeatureTransform in
theorem «R07-R7» : ∀ c : Collection, IsSplit c (split c) := by
  intro c
  refine ⟨?_, ?_, ?_, ?_⟩
  · refine perm_of_parts (fun i => ((c.numbers[i]?).map c.part).getD .test) _ _ _ _ ?_ ?_ ?_ <;>
      intro i hi <;>
      simp [Collection.InPart, List.getElem?_eq_getElem (List.mem_range.mp hi)]
  all_goals
    intro i hi
    simpa [split] using (List.mem_filter.mp hi).2
