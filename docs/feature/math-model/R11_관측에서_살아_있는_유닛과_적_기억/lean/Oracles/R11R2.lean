import UnitMemory.Own
import Oracles.Wire
import Oracles.Generate

open UnitMemory

def main : List String → IO UInt32 := Conformance.oracleMain Wire.ownCodec Generate.genStep IsOwn
