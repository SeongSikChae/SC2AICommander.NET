import UnitLifecycle.Diff
import Oracles.Wire
import Oracles.Generate

open UnitLifecycle

def main : List String → IO UInt32 := Conformance.oracleMain Wire.diffCodec Generate.genMoments IsDiff
