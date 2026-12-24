import Oracles.Wire
import Oracles.Run

open UnitLifecycle

/-- Runs the model where an implementation would run: `<requirement> <input file> <output file>`. -/
def main : List String → IO UInt32
  | ["R01-R1", i, o] => runModel Wire.stateAtCodec stateAt (Wire.showList Wire.showUnit) i o
  | ["R01-R2", i, o] => runModel Wire.tallyCodec tally (Wire.showList Wire.showTally) i o
  | ["R01-R3", i, o] => runModel Wire.unmatchedCodec unmatched (Wire.showList Wire.showEvent) i o
  | ["R01-R4", i, o] => runModel Wire.diffCodec diff Wire.showDiff i o
  | _ => do
    IO.eprintln "usage: <requirement> <input-file> <output-file>"
    return 2
