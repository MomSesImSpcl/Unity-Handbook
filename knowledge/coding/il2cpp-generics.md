# IL2CPP generics: depth limit, nested generic virtual calls, code size

For deeply nested generic types (struct pipelines, decorators, LINQ replacements), serializers that dispatch nested values, and generic libraries used at many call sites. The basic rules (specialized and shared code, fallback, generic virtual calls): [generics on IL2CPP](build-runtime.md#generics-on-il2cpp).

## Depth limit

- **Depth limit**: under OptimizeSpeed, IL2CPP silently compiles generic types nested more than 6 levels deep as fully shared code, with no warning, and the Editor never raises the limit; an 8-level struct pipeline ran slower than on Mono. Depth is 1 plus the deepest generic argument, and a generic method counts its own instantiation, so the terminal call of a chain whose type is 6 deep already runs shared. Builds stay correct up to depth 64. `--maximum-recursive-generic-depth=N` through `PlayerSettings.SetAdditionalIl2CppArgs` (experimental, project-wide) specializes depths below N.
- **Specialized levels**: a generic virtual or generic interface method that wraps its argument and dispatches again gets specialized code for only `--generic-virtual-method-iterations` levels (default 1: only the outermost call site's instantiation); deeper levels run fully shared code without warning or error (OptimizeSpeed). The option adds one level per pass, up to the depth limit.

## Code Generation setting

- **IL2CPP Code Generation** = Optimize for code size and build time (`OptimizeSize`): generates only the fully shareable version. Smaller build and faster compile, slower runtime.

## Code size

- **Cross product**: IL2CPP emits every instantiation of a generic method declared on an interface for every type that implements it, so a library whose interfaces declare generic methods and are implemented by many structs grows `GameAssembly.dll` with the square of its call sites (seen with Cistern.ValueLinq 0.0.11), while `--generics-option=EnableFullSharing` (OptimizeSize) made it linear (run-time cost not measured). Review rule: search a library's IL for generic methods on interfaces and build it at two or three call-site counts before adopting it.
- **Per call site**: without that cross product each pipeline over its own value types still adds its own instantiations. A `Where`/`Select`/`Sum` site added 0.7 KB as a hand loop, 3.2 KB with LinqGen, 6 KB with ZLinq and 15.5 KB with System.Linq (6000.7.1f1, Windows x64 IL2CPP Release); a distinct struct result type per site makes the ZLinq and System.Linq sites larger, and so does Master ([numbers](../../numbers/il2cpp.md#generic-code-size)). Count result types as well as element and functor types.
