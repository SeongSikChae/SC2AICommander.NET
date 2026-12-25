import Oracles.Wire

open FeatureTransform

def runModel {I O : Type} (codec : Conformance.Codec I O) (model : I → O) (showOutput : O → String)
    (inFile outFile : String) : IO UInt32 := do
  try
    let mut text := ""
    for line in ← IO.FS.lines inFile do
      match codec.parseInput line with
      | some x => text := text ++ showOutput (model x) ++ "\n"
      | none =>
        IO.eprintln s!"cannot be parsed: {line}"
        return 2
    IO.FS.writeFile outFile text
    return 0
  catch e =>
    IO.eprintln s!"failed: {e}"
    return 2

/-- Runs the model where an implementation would run: `<requirement> <input-file> <output-file>`. -/
def main : List String → IO UInt32
  | ["R07-R1", i, o] => runModel Wire.locationCodec cellOf Wire.showCell i o
  | ["R07-R2", i, o] => runModel Wire.quantityCodec scaled Wire.showFraction i o
  | ["R07-R3", i, o] => runModel Wire.scaledQuantityCodec restored Wire.showFraction i o
  | ["R07-R4", i, o] => runModel Wire.rosterCodec rows Wire.showRows i o
  | ["R07-R5", i, o] => runModel Wire.comparisonCodec report Wire.showReport i o
  | ["R07-R6", i, o] => runModel Wire.recordingCodec pairs Wire.showPairs i o
  | ["R07-R7", i, o] => runModel Wire.collectionCodec split Wire.showSplit i o
  | _ => do
    IO.eprintln "usage: <requirement> <input-file> <output-file>"
    return 2
