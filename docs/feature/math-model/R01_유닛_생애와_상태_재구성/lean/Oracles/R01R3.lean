import UnitLifecycle.Unmatched
import Oracles.Wire
import Oracles.Generate

open UnitLifecycle

def main : List String → IO UInt32 := Conformance.oracleMain Wire.unmatchedCodec Generate.genQuery IsUnmatched
