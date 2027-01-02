# Numbers: serialized dictionaries

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. The setup stands in each sentence.

## Dictionary fields

Rule: [dictionaries and sets](../knowledge/coding/serialized-fields.md#dictionaries-and-sets).

- Two hand-written `List`s rebuilt into a pre-sized dictionary in `OnAfterDeserialize` load faster: 10,000 `int` entries per `Instantiate` took 0.24 against 1.24 ms on IL2CPP and 0.20 against 0.42 ms on CoreCLR, 100 entries 9.5 against 21 µs and 9.0 against 12 µs (6000.7.1f1, i7-5930K); the lists hold every entry a second time unless you clear them there.
