import MatchStatistics.Basic

namespace MatchStatistics

/-- How many ways there are to pick `size` of the listed values so that their sum is accepted. Values in different
places are different, even when they are equal. -/
def ways : List Nat → Nat → (Nat → Bool) → Nat
  | [], size, accepted => if size = 0 ∧ accepted 0 then 1 else 0
  | _ :: rest, 0, accepted => ways rest 0 accepted
  | v :: rest, size + 1, accepted => ways rest (size + 1) accepted + ways rest size fun t => accepted (v + t)

def choose : Nat → Nat → Nat
  | _, 0 => 1
  | 0, _ + 1 => 0
  | n + 1, k + 1 => choose n k + choose n (k + 1)

def sumBelow (f : Nat → Nat) : Nat → Nat
  | 0 => 0
  | n + 1 => sumBelow f n + f n

theorem sumBelow_congr {f g : Nat → Nat} {n : Nat} (h : ∀ i < n, f i = g i) : sumBelow f n = sumBelow g n := by
  induction n with
  | zero => rfl
  | succ n ih => rw [sumBelow, sumBelow, ih fun i l => h i (by omega), h n (by omega)]

theorem sumBelow_add (f g : Nat → Nat) (n : Nat) : sumBelow (fun i => f i + g i) n = sumBelow f n + sumBelow g n := by
  induction n with
  | zero => rfl
  | succ n ih => simp only [sumBelow, ih]; omega

theorem sumBelow_front (f : Nat → Nat) (n : Nat) : sumBelow f (n + 1) = f 0 + sumBelow (fun i => f (i + 1)) n := by
  induction n with
  | zero => simp [sumBelow]
  | succ n ih => rw [sumBelow, ih, sumBelow]; omega

theorem choose_zero (n : Nat) : choose n 0 = 1 := by cases n <;> rfl

theorem choose_past (n k : Nat) (h : n < k) : choose n k = 0 := by
  induction n generalizing k with
  | zero => cases k with
    | zero => omega
    | succ k => rfl
  | succ n ih => cases k with
    | zero => omega
    | succ k => simp only [choose]; rw [ih k (by omega), ih (k + 1) (by omega)]

theorem choose_pos (n k : Nat) (h : k ≤ n) : 0 < choose n k := by
  induction n generalizing k with
  | zero => have : k = 0 := by omega
            subst this; decide
  | succ n ih => cases k with
    | zero => rw [choose_zero]; decide
    | succ k => simp only [choose]; have := ih k (by omega); omega

theorem choose_step (n k : Nat) : (k + 1) * choose n (k + 1) = (n - k) * choose n k := by
  induction n generalizing k with
  | zero => simp [choose]
  | succ n ih => cases k with
    | zero =>
      have := ih 0
      simp only [choose, choose_zero] at *
      omega
    | succ k =>
      have a := ih k
      have b := ih (k + 1)
      simp only [choose]
      by_cases l : k < n
      · obtain ⟨d, rfl⟩ : ∃ d, n = k + 1 + d := ⟨n - (k + 1), by omega⟩
        have e1 : k + 1 + d - k = d + 1 := by omega
        have e2 : k + 1 + d - (k + 1) = d := by omega
        have e3 : k + 1 + d + 1 - (k + 1) = d + 1 := by omega
        rw [e1] at a
        rw [e2] at b
        rw [e3]
        grind
      · rw [choose_past n (k + 1) (by omega), choose_past n (k + 1 + 1) (by omega)]
        have : n + 1 - (k + 1) = 0 := by omega
        simp [this]

theorem ways_past (values : List Nat) (size : Nat) (accepted : Nat → Bool) (h : values.length < size) :
    ways values size accepted = 0 := by
  induction values generalizing size accepted with
  | nil => simp only [ways]; simp at h; rw [ite_eq_right]; omega
  | cons v rest ih =>
    simp at h
    cases size with
    | zero => omega
    | succ size => rw [ways, ih _ _ (by omega), ih _ _ (by omega)]

theorem ways_congr (values : List Nat) (size : Nat) (p q : Nat → Bool) (h : ∀ t ≤ values.sum, p t = q t) :
    ways values size p = ways values size q := by
  induction values generalizing size p q with
  | nil => simp only [ways]; rw [h 0 (by simp)]
  | cons v rest ih =>
    simp only [List.sum_cons] at h
    cases size with
    | zero => exact ih _ _ _ fun t l => h t (by omega)
    | succ size =>
      rw [ways, ways, ih _ _ _ fun t l => h t (by omega), ih size _ _ fun t l => h (v + t) (by omega)]

theorem ways_all (values : List Nat) (size : Nat) : ways values size (fun _ => true) = choose values.length size := by
  induction values generalizing size with
  | nil => cases size <;> simp [ways, choose]
  | cons v rest ih =>
    cases size with
    | zero => rw [ways, ih, choose_zero, choose_zero]
    | succ size => rw [ways, ih, ih, List.length_cons, choose]; omega

/-- Picking a part is the same as picking what is left over. -/
theorem ways_complement (values : List Nat) (size : Nat) (accepted : Nat → Bool) (h : size ≤ values.length) :
    ways values size accepted = ways values (values.length - size) fun t => accepted (values.sum - t) := by
  induction values generalizing size accepted with
  | nil => have : size = 0 := by simpa using h
           subst this; simp [ways]
  | cons v rest ih =>
    simp only [List.length_cons, List.sum_cons] at *
    cases size with
    | zero =>
      have e : rest.length + 1 - 0 = rest.length + 1 := by omega
      rw [ways, e, ways, ways_past rest (rest.length + 1) _ (by omega), Nat.zero_add, ih 0 _ (by omega)]
      exact ways_congr _ _ _ _ fun t l => by congr 1; omega
    | succ size =>
      have e : rest.length + 1 - (size + 1) = rest.length - size := by omega
      rw [ways, e, ih size _ (by omega)]
      by_cases l : size + 1 ≤ rest.length
      · obtain ⟨m, hm⟩ : ∃ m, rest.length - size = m + 1 := ⟨rest.length - size - 1, by omega⟩
        rw [hm, ways, ih (size + 1) _ l, (by omega : rest.length - (size + 1) = m), Nat.add_comm]
        congr 1
        · exact ways_congr _ _ _ _ fun t l => by congr 1; omega
        · exact ways_congr _ _ _ _ fun t l => by congr 1; omega
      · have z : rest.length - size = 0 := by omega
        rw [ways_past rest (size + 1) _ (by omega), z, ways, Nat.zero_add]
        exact ways_congr _ _ _ _ fun t l => by congr 1; omega

/-- Equal values are picked by how many of them there are. -/
theorem ways_replicate (count v : Nat) (rest : List Nat) (size : Nat) (accepted : Nat → Bool) :
    ways (List.replicate count v ++ rest) size accepted =
      sumBelow (fun i => choose count i * if i ≤ size then ways rest (size - i) fun t => accepted (i * v + t) else 0)
        (count + 1) := by
  induction count generalizing size accepted with
  | zero => simp [sumBelow, choose_zero]
  | succ count ih =>
    rw [List.replicate_succ, List.cons_append]
    have shift : ∀ (g : Nat → Nat), sumBelow (fun i => choose (count + 1) i * g i) (count + 1 + 1) =
        sumBelow (fun i => choose count i * g i) (count + 1) + sumBelow (fun i => choose count i * g (i + 1)) (count + 1) := by
      intro g
      have a := sumBelow_front (fun i => choose (count + 1) i * g i) (count + 1)
      have b := sumBelow_front (fun i => choose count i * g i) (count + 1)
      have c : sumBelow (fun i => choose count i * g i) (count + 1 + 1) =
          sumBelow (fun i => choose count i * g i) (count + 1) := by
        rw [sumBelow, choose_past count (count + 1) (by omega)]; simp
      have d := sumBelow_add (fun i => choose count i * g (i + 1)) (fun i => choose count (i + 1) * g (i + 1)) (count + 1)
      have e : sumBelow (fun i => choose (count + 1) (i + 1) * g (i + 1)) (count + 1) =
          sumBelow (fun i => choose count i * g (i + 1) + choose count (i + 1) * g (i + 1)) (count + 1) :=
        sumBelow_congr fun i _ => by rw [choose, Nat.add_mul]
      simp only [choose_zero] at *
      omega
    rw [shift]
    cases size with
    | zero =>
      rw [ways, ih]
      have z : sumBelow (fun i => choose count i *
          if i + 1 ≤ 0 then ways rest (0 - (i + 1)) fun t => accepted ((i + 1) * v + t) else 0) (count + 1) = 0 := by
        rw [sumBelow_congr (g := fun _ => 0) fun i _ => by simp]
        generalize count + 1 = n
        induction n with
        | zero => rfl
        | succ n h => rw [sumBelow, h]
      rw [z]; rfl
    | succ size =>
      rw [ways, ih, ih]
      congr 1
      refine sumBelow_congr fun i _ => ?_
      by_cases l : i ≤ size
      · rw [ite_eq_left l, ite_eq_left (by omega), (by omega : size + 1 - (i + 1) = size - i)]
        congr 2
        funext t
        congr 1
        rw [Nat.succ_mul]; omega
      · rw [ite_eq_right l, ite_eq_right (by omega)]

/-- `choose n k`, `choose n (k + 1)` and so on, each from the one before it. -/
def rowFrom (n k current : Nat) : Nat → List Nat
  | 0 => []
  | length + 1 => current :: rowFrom n (k + 1) (current * (n - k) / (k + 1)) length

def row (n : Nat) : Array Nat := (rowFrom n 0 1 (n + 1)).toArray

theorem rowFrom_get (n k length i : Nat) : (rowFrom n k (choose n k) length)[i]? =
    if i < length then some (choose n (k + i)) else none := by
  induction length generalizing k i with
  | zero => simp [rowFrom]
  | succ length ih =>
    have next : choose n k * (n - k) / (k + 1) = choose n (k + 1) := by
      rw [Nat.mul_comm, ← choose_step, Nat.mul_div_cancel_left _ (by omega)]
    rw [rowFrom, next]
    cases i with
    | zero => simp
    | succ i => simp only [List.getElem?_cons_succ, ih]; simp [Nat.add_assoc, Nat.add_comm 1 i]

theorem row_get (n k : Nat) : (row n).getD k 0 = choose n k := by
  have h := rowFrom_get n 0 (n + 1) k
  rw [choose_zero, Nat.zero_add] at h
  unfold row
  rw [Array.getD_eq_getD_getElem?, List.getElem?_toArray, h]
  split
  · rfl
  · rw [choose_past n k (by omega)]; rfl

/-- The same count for `twos` values of two, `ones` values of one and `zeros` values of zero, by how many of each
kind are picked. -/
def waysByKind (twos ones zeros size : Nat) (accepted : Nat → Bool) : Nat :=
  let forTwos := row twos
  let forOnes := row ones
  let forZeros := row zeros
  sumBelow (fun i => if i ≤ size then
      forTwos.getD i 0 * sumBelow (fun j => if j ≤ size - i ∧ accepted (i * 2 + j) then
        forOnes.getD j 0 * forZeros.getD (size - i - j) 0 else 0) (ones + 1)
    else 0) (twos + 1)

theorem ways_zeros (zeros size : Nat) (accepted : Nat → Bool) :
    ways (List.replicate zeros 0) size accepted = if accepted 0 then choose zeros size else 0 := by
  by_cases a : accepted 0 = true
  · rw [ways_congr _ _ accepted (fun _ => true) (by simp; exact a), ways_all]; simp [a]
  · rw [ways_congr _ _ accepted (fun _ => false) (by simpa using a), ite_eq_right a]
    generalize List.replicate zeros 0 = values
    induction values generalizing size with
    | nil => simp [ways]
    | cons v rest ih => cases size <;> simp [ways, ih]

theorem waysByKind_eq (twos ones zeros size : Nat) (accepted : Nat → Bool) :
    waysByKind twos ones zeros size accepted =
      ways (List.replicate twos 2 ++ (List.replicate ones 1 ++ List.replicate zeros 0)) size accepted := by
  rw [ways_replicate]
  unfold waysByKind
  refine sumBelow_congr fun i _ => ?_
  by_cases l : i ≤ size
  · rw [ite_eq_left l, ite_eq_left l, row_get, ways_replicate]
    congr 1
    refine sumBelow_congr fun j _ => ?_
    by_cases m : j ≤ size - i
    · rw [ite_eq_left m, ways_zeros, row_get, row_get]
      by_cases a : accepted (i * 2 + j) = true <;> simp [m, a]
    · simp [m]
  · simp [l]

end MatchStatistics
