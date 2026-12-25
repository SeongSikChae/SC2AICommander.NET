import SelectionTracking.Recipients
import Oracles.Wire
import Oracles.Generate

open SelectionTracking

def main : List String → IO UInt32 :=
  Conformance.oracleMain Wire.recipientsCodec Generate.genEntries IsRecipients
