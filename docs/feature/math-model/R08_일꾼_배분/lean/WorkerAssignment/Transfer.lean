import WorkerAssignment.Basic

namespace WorkerAssignment

/-- A site with its workers before and after. -/
structure Change where
  base : Nat
  before : Nat
  after : Nat
  deriving Inhabited

def workersBefore (sites : List Change) : Nat := sumTo sites.length fun k => (sites.getD k default).before
def workersAfter (sites : List Change) : Nat := sumTo sites.length fun k => (sites.getD k default).after

/-- What the sites gain in all comes from the idle workers. -/
structure Rebalance where
  sites : List Change
  covered : workersBefore sites ≤ workersAfter sites

/-- `source` is `none` for the idle workers. -/
structure Transfer where
  source : Option Nat
  target : Nat
  count : Nat
  deriving DecidableEq

abbrev Pair := Option Nat × Nat

def Transfer.pair (t : Transfer) : Pair := (t.source, t.target)

def Rebalance.size (r : Rebalance) : Nat := r.sites.length
def Rebalance.site (r : Rebalance) (k : Nat) : Change := r.sites.getD k default

/-- How many workers must leave the source. -/
def Rebalance.leaving (r : Rebalance) : Option Nat → Nat
  | some k => (r.site k).before - (r.site k).after
  | none => workersAfter r.sites - workersBefore r.sites

/-- How many workers must come to the site. -/
def Rebalance.coming (r : Rebalance) (k : Nat) : Nat := (r.site k).after - (r.site k).before

def sitePairs (n : Nat) : List (Nat × Nat) := (List.range n).flatMap fun i => (List.range n).map fun j => (i, j)

/-- Pairs in the same base first, then pairs in different bases, then the idle workers. Within each part
the earlier source goes first, and then the earlier target. -/
def Rebalance.pairs (r : Rebalance) : List Pair :=
  let sameBase := fun p : Nat × Nat => decide ((r.site p.1).base = (r.site p.2).base)
  ((sitePairs r.size).filter sameBase ++ (sitePairs r.size).filter fun p => !sameBase p).map
    (fun p => (some p.1, p.2)) ++
  (List.range r.size).map fun j => (none, j)

def less {α : Type} [DecidableEq α] (f : α → Nat) (a : α) (n : Nat) : α → Nat :=
  fun b => if b = a then f b - n else f b

/-- Pair by pair, the amount is the smaller of what still has to leave and what still has to come. -/
def TakesInOrder (amount : Pair → Nat) : (leaving : Option Nat → Nat) → (coming : Nat → Nat) → List Pair → Prop
  | _, _, [] => True
  | leaving, coming, p :: rest =>
    amount p = min (leaving p.1) (coming p.2) ∧
      TakesInOrder amount (less leaving p.1 (amount p)) (less coming p.2 (amount p)) rest

def decideTakesInOrder (amount : Pair → Nat) :
    (leaving : Option Nat → Nat) → (coming : Nat → Nat) → (ps : List Pair) →
      Decidable (TakesInOrder amount leaving coming ps)
  | _, _, [] => isTrue trivial
  | leaving, coming, p :: rest =>
    have := decideTakesInOrder amount (less leaving p.1 (amount p)) (less coming p.2 (amount p)) rest
    inferInstanceAs (Decidable (_ ∧ _))

instance (amount : Pair → Nat) (leaving : Option Nat → Nat) (coming : Nat → Nat) (ps : List Pair) :
    Decidable (TakesInOrder amount leaving coming ps) := decideTakesInOrder amount leaving coming ps

def countWhere (out : List Transfer) (which : Transfer → Bool) : Nat := ((out.filter which).map (·.count)).sum

def amountOf (out : List Transfer) (p : Pair) : Nat := countWhere out fun t => t.pair = p
def sentFrom (out : List Transfer) (source : Option Nat) : Nat := countWhere out fun t => t.source = source
def sentTo (out : List Transfer) (target : Nat) : Nat := countWhere out fun t => t.target = target

/-- The transfers may be in any order. A pair is there at most once, and only with someone to move. -/
def IsTransferList (r : Rebalance) (out : List Transfer) : Prop :=
  (∀ t ∈ out, 0 < t.count ∧ t.pair ∈ r.pairs) ∧
  (out.map (·.pair)).Nodup ∧
  sentFrom out none = r.leaving none ∧
  (∀ k < r.size, sentFrom out (some k) = r.leaving (some k) ∧ sentTo out k = r.coming k) ∧
  TakesInOrder (amountOf out) r.leaving r.coming r.pairs

instance (r : Rebalance) (out : List Transfer) : Decidable (IsTransferList r out) := by
  unfold IsTransferList; infer_instance

def transfersFor : (leaving : Option Nat → Nat) → (coming : Nat → Nat) → List Pair → List Transfer
  | _, _, [] => []
  | leaving, coming, p :: rest =>
    let amount := min (leaving p.1) (coming p.2)
    let later := transfersFor (less leaving p.1 amount) (less coming p.2 amount) rest
    if amount = 0 then later else ⟨p.1, p.2, amount⟩ :: later

def transfers (r : Rebalance) : List Transfer := transfersFor r.leaving r.coming r.pairs

theorem countWhere_cons (t : Transfer) (out : List Transfer) (which : Transfer → Bool) :
    countWhere (t :: out) which = (if which t then t.count else 0) + countWhere out which := by
  unfold countWhere
  by_cases h : which t <;> simp [h]

theorem countWhere_step (p : Pair) (amount : Nat) (later : List Transfer) (which : Transfer → Bool) :
    countWhere (if amount = 0 then later else ⟨p.1, p.2, amount⟩ :: later) which =
      (if which ⟨p.1, p.2, amount⟩ then amount else 0) + countWhere later which := by
  by_cases zero : amount = 0
  · simp [zero]
  · simp only [zero, ite_false, countWhere_cons]

theorem transfersFor_valid (leaving : Option Nat → Nat) (coming : Nat → Nat) (ps : List Pair) :
    (∀ t ∈ transfersFor leaving coming ps, 0 < t.count) ∧
      ((transfersFor leaving coming ps).map (·.pair)).Sublist ps := by
  induction ps generalizing leaving coming with
  | nil => simp [transfersFor]
  | cons p rest ih =>
    obtain ⟨some, sub⟩ := ih (less leaving p.1 (min (leaving p.1) (coming p.2)))
      (less coming p.2 (min (leaving p.1) (coming p.2)))
    simp only [transfersFor]
    split
    · exact ⟨some, sub.cons p⟩
    · refine ⟨fun t member => ?_, sub.cons_cons p⟩
      rcases List.mem_cons.mp member with rfl | member
      · simp only; omega
      · exact some t member

theorem amountOf_eq_zero {out : List Transfer} {ps : List Pair} {p : Pair}
    (sub : (out.map (·.pair)).Sublist ps) (absent : p ∉ ps) : amountOf out p = 0 := by
  have none : out.filter (fun t => decide (t.pair = p)) = [] := by
    refine List.filter_eq_nil_iff.mpr fun t member => ?_
    have : t.pair ∈ ps := sub.subset (List.mem_map_of_mem member)
    simp only [decide_eq_true_eq]
    rintro rfl; exact absent this
  simp [amountOf, countWhere, none]

theorem takesInOrder_of (amount : Pair → Nat) (leaving : Option Nat → Nat) (coming : Nat → Nat) (ps : List Pair)
    (distinct : ps.Nodup) (same : ∀ p ∈ ps, amount p = amountOf (transfersFor leaving coming ps) p) :
    TakesInOrder amount leaving coming ps := by
  induction ps generalizing leaving coming with
  | nil => trivial
  | cons p rest ih =>
    obtain ⟨absent, distinct⟩ := List.nodup_cons.mp distinct
    have sub := (transfersFor_valid (less leaving p.1 (min (leaving p.1) (coming p.2)))
      (less coming p.2 (min (leaving p.1) (coming p.2))) rest).2
    have head : amount p = min (leaving p.1) (coming p.2) := by
      rw [same p List.mem_cons_self]
      simp only [transfersFor, amountOf, countWhere_step]
      have := amountOf_eq_zero sub absent
      simp only [amountOf] at this
      rw [this]
      simp [Transfer.pair]
    refine ⟨head, ?_⟩
    rw [head]
    refine ih _ _ distinct fun q member => ?_
    rw [same q (List.mem_cons_of_mem _ member)]
    have ne : p ≠ q := by rintro rfl; exact absent member
    simp only [transfersFor, amountOf, countWhere_step]
    simp [Transfer.pair, ne]

/-- What still has to leave and to come after all pairs. -/
def remaining : (leaving : Option Nat → Nat) → (coming : Nat → Nat) → List Pair → (Option Nat → Nat) × (Nat → Nat)
  | leaving, coming, [] => (leaving, coming)
  | leaving, coming, p :: rest =>
    let amount := min (leaving p.1) (coming p.2)
    remaining (less leaving p.1 amount) (less coming p.2 amount) rest

theorem remaining_le (leaving : Option Nat → Nat) (coming : Nat → Nat) (ps : List Pair) :
    (∀ s, (remaining leaving coming ps).1 s ≤ leaving s) ∧ ∀ k, (remaining leaving coming ps).2 k ≤ coming k := by
  induction ps generalizing leaving coming with
  | nil => simp [remaining]
  | cons p rest ih =>
    obtain ⟨sources, targets⟩ := ih (less leaving p.1 (min (leaving p.1) (coming p.2)))
      (less coming p.2 (min (leaving p.1) (coming p.2)))
    refine ⟨fun s => ?_, fun k => ?_⟩
    · have := sources s
      simp only [remaining]
      refine Nat.le_trans this ?_
      unfold less; split <;> omega
    · have := targets k
      simp only [remaining]
      refine Nat.le_trans this ?_
      unfold less; split <;> omega

theorem sent_add_remaining (leaving : Option Nat → Nat) (coming : Nat → Nat) (ps : List Pair) :
    (∀ s, sentFrom (transfersFor leaving coming ps) s + (remaining leaving coming ps).1 s = leaving s) ∧
      ∀ k, sentTo (transfersFor leaving coming ps) k + (remaining leaving coming ps).2 k = coming k := by
  induction ps generalizing leaving coming with
  | nil => simp [transfersFor, remaining, sentFrom, sentTo, countWhere]
  | cons p rest ih =>
    obtain ⟨sources, targets⟩ := ih (less leaving p.1 (min (leaving p.1) (coming p.2)))
      (less coming p.2 (min (leaving p.1) (coming p.2)))
    refine ⟨fun s => ?_, fun k => ?_⟩
    · have := sources s
      simp only [transfersFor, remaining, sentFrom, countWhere_step, decide_eq_true_eq] at this ⊢
      by_cases h : p.1 = s
      · subst h; simp only [less, ite_true] at this ⊢; omega
      · simp only [less, h, Ne.symm h, ite_false] at this ⊢; omega
    · have := targets k
      simp only [transfersFor, remaining, sentTo, countWhere_step, decide_eq_true_eq] at this ⊢
      by_cases h : p.2 = k
      · subst h; simp only [less, ite_true] at this ⊢; omega
      · simp only [less, h, Ne.symm h, ite_false] at this ⊢; omega

theorem remaining_done {leaving : Option Nat → Nat} {coming : Nat → Nat} {ps : List Pair} {p : Pair}
    (member : p ∈ ps) :
    (remaining leaving coming ps).1 p.1 = 0 ∨ (remaining leaving coming ps).2 p.2 = 0 := by
  induction ps generalizing leaving coming with
  | nil => simp at member
  | cons q rest ih =>
    simp only [remaining]
    rcases List.mem_cons.mp member with rfl | member
    · have := remaining_le (less leaving p.1 (min (leaving p.1) (coming p.2)))
        (less coming p.2 (min (leaving p.1) (coming p.2))) rest
      have source := this.1 p.1
      have target := this.2 p.2
      simp only [less, ite_true] at source target
      omega
    · exact ih member

def sources (n : Nat) (f : Option Nat → Nat) : Nat := sumTo n (fun k => f (some k)) + f none

theorem sumTo_less {n i m : Nat} {f : Nat → Nat} (inside : i < n) (enough : m ≤ f i) :
    sumTo n (less f i m) + m = sumTo n f := by
  induction n with
  | zero => omega
  | succ n ih =>
    simp only [sumTo]
    by_cases last : i = n
    · subst last
      have before : sumTo i (less f i m) = sumTo i f :=
        sumTo_congr fun k hk => by simp [less, show k ≠ i by omega]
      have here : less f i m i = f i - m := by simp [less]
      omega
    · have := ih (by omega)
      simp only [less, show n ≠ i by omega, ite_false] at this ⊢
      omega

theorem sources_less {n m : Nat} {f : Option Nat → Nat} {s : Option Nat} (inside : ∀ k ∈ s, k < n)
    (enough : m ≤ f s) : sources n (less f s m) + m = sources n f := by
  unfold sources
  cases s with
  | none =>
    rw [sumTo_congr (g := fun k => f (some k)) fun k _ => by simp [less]]
    simp only [less, ite_true]; omega
  | some i =>
    have := sumTo_less (n := n) (i := i) (m := m) (f := fun k => f (some k)) (inside i rfl) enough
    rw [sumTo_congr (g := less (fun k => f (some k)) i m) fun k _ => by simp [less]]
    simp only [less, reduceCtorEq, ite_false] at this ⊢
    omega

theorem remaining_balance {n : Nat} (leaving : Option Nat → Nat) (coming : Nat → Nat) (ps : List Pair)
    (inside : ∀ p ∈ ps, (∀ k ∈ p.1, k < n) ∧ p.2 < n) (balance : sources n leaving = sumTo n coming) :
    sources n (remaining leaving coming ps).1 = sumTo n (remaining leaving coming ps).2 := by
  induction ps generalizing leaving coming with
  | nil => exact balance
  | cons p rest ih =>
    simp only [remaining]
    refine ih _ _ (fun q member => inside q (List.mem_cons_of_mem _ member)) ?_
    have here := inside p List.mem_cons_self
    have left := sources_less (f := leaving) here.1 (Nat.min_le_left (leaving p.1) (coming p.2))
    have right := sumTo_less (f := coming) here.2 (Nat.min_le_right (leaving p.1) (coming p.2))
    omega

theorem mem_pairs {r : Rebalance} {p : Pair} : p ∈ r.pairs ↔ (∀ k ∈ p.1, k < r.size) ∧ p.2 < r.size := by
  obtain ⟨source, target⟩ := p
  cases source with
  | none => simp [Rebalance.pairs]
  | some i =>
    by_cases same : (r.site i).base = (r.site target).base <;> simp [Rebalance.pairs, sitePairs, same]

theorem nodup_pairs (r : Rebalance) : r.pairs.Nodup := by
  have all : (sitePairs r.size).Nodup := by
    unfold sitePairs List.Nodup
    rw [List.pairwise_flatMap]
    refine ⟨fun i _ => ?_, ?_⟩
    · rw [List.pairwise_map]
      exact List.nodup_range.imp fun ne same => ne (by simpa using same)
    · exact List.nodup_range.imp fun ne p hp q hq same => by
        simp only [List.mem_map] at hp hq
        obtain ⟨_, _, rfl⟩ := hp
        obtain ⟨_, _, rfl⟩ := hq
        exact ne (by simpa using congrArg Prod.fst same)
  unfold Rebalance.pairs
  simp only
  rw [List.nodup_append]
  refine ⟨?_, ?_, ?_⟩
  · unfold List.Nodup
    rw [List.pairwise_map]
    refine List.Pairwise.imp (R := (· ≠ ·)) ?_ ?_
    · intro p q ne same
      simp only [Prod.mk.injEq, Option.some.injEq] at same
      exact ne (Prod.ext same.1 same.2)
    · refine List.nodup_append.mpr ⟨all.filter _, all.filter _, fun p hp q hq same => ?_⟩
      subst same
      simp only [List.mem_filter] at hp hq
      simp [hp.2] at hq
  · unfold List.Nodup
    rw [List.pairwise_map]
    exact List.nodup_range.imp fun ne same => ne (by simpa using same)
  · intro p hp q hq same
    subst same
    simp only [List.mem_map] at hp hq
    obtain ⟨_, _, rfl⟩ := hp
    obtain ⟨_, _, h⟩ := hq
    simp at h

theorem balanced (r : Rebalance) : sources r.size r.leaving = sumTo r.size r.coming := by
  have swap : sumTo r.size (fun k => r.leaving (some k)) + workersAfter r.sites =
      sumTo r.size r.coming + workersBefore r.sites := by
    unfold workersAfter workersBefore
    refine Nat.le_antisymm (sumTo_pair_le fun k _ => ?_) (sumTo_pair_le fun k _ => ?_) <;>
      simp only [Rebalance.leaving, Rebalance.coming, Rebalance.site] <;> omega
  have := r.covered
  simp only [sources]
  rw [show r.leaving none = workersAfter r.sites - workersBefore r.sites from rfl]
  omega

theorem eq_zero_of_sumTo {n : Nat} {f : Nat → Nat} (h : sumTo n f = 0) : ∀ k < n, f k = 0 := by
  induction n with
  | zero => intro k hk; omega
  | succ n ih =>
    simp only [sumTo] at h
    intro k hk
    by_cases last : k = n
    · subst last; omega
    · exact ih (by omega) k (by omega)

theorem isTransferList_transfers (r : Rebalance) : IsTransferList r (transfers r) := by
  obtain ⟨some, sub⟩ := transfersFor_valid r.leaving r.coming r.pairs
  obtain ⟨fromSource, toTarget⟩ := sent_add_remaining r.leaving r.coming r.pairs
  have balance := remaining_balance r.leaving r.coming r.pairs (fun p member => mem_pairs.mp member) (balanced r)
  have done : ∀ (s : Option Nat) (j : Nat), (∀ k ∈ s, k < r.size) → j < r.size →
      (remaining r.leaving r.coming r.pairs).1 s = 0 ∨ (remaining r.leaving r.coming r.pairs).2 j = 0 :=
    fun s j hs hj => remaining_done (p := (s, j)) (mem_pairs.mpr ⟨hs, hj⟩)
  have noneComing : sumTo r.size (remaining r.leaving r.coming r.pairs).2 = 0 := by
    refine Classical.byContradiction fun more => ?_
    obtain ⟨j, hj, pos⟩ := exists_lt_of_sumTo_lt (n := r.size) (f := fun _ => 0)
      (g := (remaining r.leaving r.coming r.pairs).2) (by
        rw [show sumTo r.size (fun _ => 0) = 0 from by induction r.size <;> simp [sumTo, *]]; omega)
    have empty : sources r.size (remaining r.leaving r.coming r.pairs).1 = 0 := by
      unfold sources
      rw [sumTo_congr (g := fun _ => 0) fun k hk => (done (Option.some k) j (by simpa using hk) hj).resolve_right (by omega),
        (done none j (by simp) hj).resolve_right (by omega)]
      induction r.size <;> simp [sumTo, *]
    omega
  have noneLeaving : sources r.size (remaining r.leaving r.coming r.pairs).1 = 0 := by omega
  unfold sources at noneLeaving
  refine ⟨fun t member => ⟨some t member, sub.subset (List.mem_map_of_mem member)⟩, sub.nodup (nodup_pairs r), ?_,
    fun k hk => ⟨?_, ?_⟩, takesInOrder_of _ _ _ _ (nodup_pairs r) fun _ _ => rfl⟩
  · have := fromSource none
    unfold transfers; omega
  · have := fromSource (Option.some k)
    have zero : (remaining r.leaving r.coming r.pairs).1 (Option.some k) = 0 :=
      eq_zero_of_sumTo (f := fun k => (remaining r.leaving r.coming r.pairs).1 (Option.some k)) (by omega) k hk
    unfold transfers; omega
  · have := toTarget k
    have zero := eq_zero_of_sumTo noneComing k hk
    unfold transfers; omega

end WorkerAssignment

open WorkerAssignment in
theorem «R08-R2» : ∀ r : Rebalance, IsTransferList r (transfers r) := isTransferList_transfers
