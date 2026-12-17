# GlobalKeyboardCapture.GS1

Call new Gs1Parser().Parse(scan.RawValue) and check IsValid before consuming any fields. The retail profile requires AI 01 with a valid 14-digit GTIN check digit. It accepts optional AI 10, 17 and 21, plus AIM prefixes ]C1, ]d2, ]Q3 and ]e0. Day 00 resolves to the last day of that month. Pass a TimeProvider for reproducible year resolution.

Variable fields require ASCII 29 before another field. Without a separator the rest of the string belongs to the variable field. Configure the scanner to transmit GS as a character and verify the actual keyboard layout. Human readable parentheses and Digital Link URLs are outside this profile. This decoder validates syntax, not allocation of company prefixes.

Reference rules and test data are documented in the [GS1 syntax dictionary](https://github.com/gs1/gs1-syntax-dictionary).
