# Changelog

## [2.0.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v2.0.1...v2.0.2) (2026-12-30)


### Bug Fixes

* empty PooledQueue and RingBuffer on Dispose ([#251](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/251)) ([09bdd17](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/09bdd17da9ff7f0e27ae6043518f03d8fd1619c9))


### Performance Improvements

* mix hashes, count tombstones and mask probes in span dictionaries ([#243](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/243)) ([cf747bc](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/cf747bce9c173bad75b58f8e42b8a49458973114))

## [2.0.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v2.0.0...v2.0.1) (2026-11-22)


### Bug Fixes

* build the generators against Roslyn 5.0 so every .NET 10 SDK loads them ([#224](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/224)) ([f0bc76d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/f0bc76de67f95ef8856701b78ba27a4b8da7cf64))

## [2.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.3.1...v2.0.0) (2026-11-21)


### ⚠ BREAKING CHANGES

* netstandard2.1, net8.0 and net9.0 assets are no longer shipped; GetEnumerator on HeapPooledList, HeapPooledQueue, HeapPooledStack, HeapFixedSizeList, HeapRingBuffer, HeapSpanDictionary and ConcurrentHeapSpanDictionary returns a public struct Enumerator; HeapSpanDictionary.Keys and .Values return KeyCollection and ValueCollection; IsReadOnly, Add, Remove and Clear on those views are now explicit ICollection<T> members; the ConcurrentHeapSpanDictionary enumerator owns a pooled buffer and must be disposed exactly once and not copied; enumerating a HeapSpanDictionary throws InvalidOperationException when a key is added or the dictionary is cleared or disposed during the loop; ZAC013 is now an error; Dispose now empties HeapPooledList, HeapPooledQueue and HeapRingBuffer. See the migration notes in the release.

### Features

* return KeyCollection and ValueCollection with struct enumerators from HeapSpanDictionary Keys and Values ([19b3c16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/19b3c16371cb9026750da4ea6c3edf57c6ca810a))
* return struct enumerators from the Heap* collections so foreach allocates nothing ([19b3c16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/19b3c16371cb9026750da4ea6c3edf57c6ca810a))
* target net10.0 and net11.0, drop netstandard2.1, net8.0 and net9.0 ([19b3c16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/19b3c16371cb9026750da4ea6c3edf57c6ca810a))


### Bug Fixes

* empty HeapPooledList, HeapPooledQueue and HeapRingBuffer on Dispose ([19b3c16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/19b3c16371cb9026750da4ea6c3edf57c6ca810a))
* **generators:** report ZAC013 as an error instead of skipping generation with a warning ([19b3c16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/19b3c16371cb9026750da4ea6c3edf57c6ca810a))
* throw InvalidOperationException when a HeapSpanDictionary changes during its enumeration ([19b3c16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/19b3c16371cb9026750da4ea6c3edf57c6ca810a))

## [1.3.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.3.0...v1.3.1) (2026-11-16)


### Bug Fixes

* embed PDBs so Go to Definition shows the package source ([#212](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/212)) ([d7d1528](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/d7d1528ceb26f3563d7f78066d75bd96d892e799))

## [1.3.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.2.5...v1.3.0) (2026-11-11)


### Features

* add net11.0 target ([#198](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/198)) ([ed5cb70](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/ed5cb706c981065c8945fadf2db8fd20d38cc1fb))


### Documentation

* add context7.json to claim the library on Context7 ([#200](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/200)) ([5acde2b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/5acde2b41ede49beef9b1fff982c953d107de63d))

## [1.2.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.2.4...v1.2.5) (2026-10-29)


### Bug Fixes

* avoid int overflow in dictionary probe index ([#187](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/187)) ([3802b17](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/3802b172599e5ca841a45cf7038040d757d711df)), closes [#186](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/186)

## [1.2.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.2.3...v1.2.4) (2026-10-18)


### Performance

* wrap ring-buffer and queue indexes without a division ([#175](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/175)) ([ee2b6bb](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/ee2b6bb31e6b1a55f7254c22c0d3bba7c911ac4f))

## [1.2.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.2.2...v1.2.3) (2026-10-16)


### Documentation

* rewrite the readme as a product page ([#165](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/165)) ([58d0bfa](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/58d0bfa13b63d79c9ccb32a12ba0dcbd27c43c1c))

## [1.2.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.2.1...v1.2.2) (2026-10-15)


### Documentation

* match the README claims to the collection types ([#160](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/160)) ([874f5d2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/874f5d2240203b0d8875d329bc371620a959b60a))


### Tests

* measure allocation tests with AllocationGate ([#162](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/162)) ([cc1e1cd](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/cc1e1cdfa54e12113bba49c570d71bc3f3f23239)), closes [#159](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/159)

## [1.2.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.2.0...v1.2.1) (2026-10-11)


### Performance

* cache HeapSpanDictionary key and value views, pool the concurrent snapshot ([#153](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/153)) ([d00fac4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/d00fac4e9c69e0615c260dd477b4cc4b3309f377)), closes [#151](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/151)

## [1.2.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.11...v1.2.0) (2026-10-10)


### Features

* mark ZeroAlloc.Collections as AOT-compatible ([#149](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/149)) ([3375a60](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/3375a60f66ed8051d3308bcb357ae9374a788385))

## [1.1.11](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.10...v1.1.11) (2026-09-30)


### Bug Fixes

* generate nested and generic types into the real type ([#144](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/144)) ([2185e13](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/2185e133562d9b22dc011dd0614b0ab446b13293)), closes [#141](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/141)
* name generated files after the namespace and containing types ([#142](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/142)) ([2cb9fe9](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/2cb9fe90285a216f9c9e161fa88330e2277bd8d7)), closes [#140](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/140)

## [1.1.10](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.9...v1.1.10) (2026-09-28)


### Tests

* cover value types in the AOT smoke ([#137](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/137)) ([7eba8eb](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/7eba8eb68497de636ff75e387e748970aad5bdb0))
* run the AOT smoke on the net10 ILCompiler ([#139](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/139)) ([336ba1b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/336ba1b879eebeabd6b07bac4a445349d710a976))

## [1.1.9](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.8...v1.1.9) (2026-09-27)


### Refactoring

* replace ErrorProne.NET with the readonly-struct IDE rules ([#133](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/133)) ([adaaa82](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/adaaa825ccf1c82f050908fafa18727399b4ad92))

## [1.1.8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.7...v1.1.8) (2026-09-25)


### Bug Fixes

* mark released analyzer rules and public api as shipped and automate the move ([#127](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/127)) ([1cb6082](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/1cb6082bb39ad3c27fec1cc24f17d370a4e44991))

## [1.1.7](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.6...v1.1.7) (2026-09-20)


### Bug Fixes

* pack every src package instead of a hardcoded list ([#115](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/115)) ([6fc9122](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/6fc91229e61e88a58dabe2d89c1731402aa5e205))


### Tests

* make ToArray snapshot contention deterministic ([#117](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/117)) ([84eec2a](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/84eec2a1ac896cfaa5595a16b590dccdf73e50f4))

## [1.1.6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.5...v1.1.6) (2026-09-20)


### Bug Fixes

* **ci:** pin the SDK floor at the .NET 10 GA band, not the newest patch ([#112](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/112)) ([bcaa3c3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/bcaa3c3b4801956f75339986c6e0b66307062a54))

## [1.1.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.4...v1.1.5) (2026-09-19)


### Bug Fixes

* **ci:** stamp the assembly version when publishing from a manifest ([#108](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/108)) ([7f01eeb](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/7f01eeb1b33a5e4cbff7f3780a75b7bb732501ca))

## [1.1.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.3...v1.1.4) (2026-08-14)


### Tests

* make the two concurrency guards independent of scheduler luck ([#50](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/50)) ([a0afa3a](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/a0afa3a7601e85fc198ef0337042824f483f8141))

## [1.1.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.2...v1.1.3) (2026-08-12)


### Bug Fixes

* turn warnings into errors, and correct what that surfaced ([#46](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/46)) ([cfe0838](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/cfe08385353db3a2927d9d2467ff0a194e89f054))

## [1.1.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.1...v1.1.2) (2026-05-12)


### Bug Fixes

* **readme:** absolute GitHub URLs so nuget.org links resolve ([#29](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/29)) ([06e4375](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/06e4375c24e1e2b9f526a29d0ab43acc87025b66))

## [1.1.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.1.0...v1.1.1) (2026-05-03)


### Bug Fixes

* **release-please:** drop pre-major flags (package is post-1.0) ([#23](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/23)) ([7c213aa](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/7c213aa8c58af824be49416142a0ce9b944120ba))

## [1.1.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.0.1...v1.1.0) (2026-05-01)


### Features

* lock public API surface (PublicApiAnalyzers + api-compat gate) ([#21](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/21)) ([7e0f7a4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/7e0f7a41e0bee13a0e0b61784e57114edfd7af4e))

## [1.0.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v1.0.0...v1.0.1) (2026-04-29)


### Documentation

* **readme:** standardize 5-badge set ([907c46e](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/907c46e85eca1af20e9d4c8d3c56b7d10eebb677))
* **readme:** standardize 5-badge set (NuGet/Build/License/AOT/Sponsors) ([60d6984](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/60d698449108355013b6d13fb9caa61bb54ec076))

## [1.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.7...v1.0.0) (2026-04-28)


### Miscellaneous

* **release:** promote to 1.0.0 stability milestone ([a68dade](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/a68dade5286af00cb12f43bd815138e21eb8cac1))

## 1.0.0

Stability milestone — public API of `ZeroAlloc.Collections` is now considered stable. No code changes from 0.1.6; this release marks the transition out of pre-1.0 SemVer.

## [0.1.7](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.6...v0.1.7) (2026-04-28)


### Documentation

* add GitHub Sponsors badge to README ([3f964f9](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/3f964f9d8d99974f9749b8b7693f07726ea855bc))

## [0.1.6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.5...v0.1.6) (2026-04-24)


### Features

* **collections:** ConcurrentHeapSpanDictionary - thread-safe pooled hash map ([#13](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/issues/13)) ([5e928fc](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/5e928fcfbcb646cebb384343b8a7c7ce3c8f5cb8))

## [0.1.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.4...v0.1.5) (2026-04-01)


### Bug Fixes

* show package icon on NuGet.org ([14f3608](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/14f3608c11a79e247c6fbef17b7e93c02c3d7321))
* show package icon on NuGet.org ([e49920b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/e49920b43c289b0842f526ae73ccb8ce3cc41931))

## [0.1.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.3...v0.1.4) (2026-04-01)


### Bug Fixes

* set slug: / on getting-started for root URL ([d121494](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/d121494dd0056ef2297720ce914aeca55c49b17d))

## [0.1.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.2...v0.1.3) (2026-03-31)


### Bug Fixes

* repair release pack — NoBuild conflict, XML docs, and analyzer release tracking ([1bab2c9](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/1bab2c9d6638f137c833f49139f9e67cd481ceac))
* repair release pack — NoBuild conflict, XML docs, and analyzer tracking ([686208a](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/686208ab042a2ebd0fe45b936a84133b265a663a))

## [0.1.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.1...v0.1.2) (2026-03-31)


### Bug Fixes

* address all code review issues — pooling, correctness, and API consistency ([d596b81](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/d596b817efd3af429affa779538d4619e770bc0f))
* generator diagnostics, incremental caching, and RingBuffer over-clear ([df9e710](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/df9e7102dd1afc7d98eaa0661c44a2f3984b6e93))
* generator diagnostics, incremental caching, and RingBuffer over-clear ([f137fd5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/f137fd52b4a0afe05881963a45288898b2d9ef59))

## [0.1.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/compare/v0.1.0...v0.1.1) (2026-03-31)


### Features

* **fixed-size-list:** add FixedSizeList&lt;T&gt; ref struct ([e06bbb3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/e06bbb32f25adc2e5eeaebe7fe8059fe74510868))
* **fixed-size-list:** add HeapFixedSizeList&lt;T&gt; ([636041d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/636041db02fa438e165a4948d9d82fadefa6de09))
* **generators:** add source generators, marker attributes, and diagnostic analyzer ([7d6ce1a](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/7d6ce1ae2b3008d4d6295c70ca5d052aed757ba6))
* **pooled-list:** add HeapPooledList&lt;T&gt; with IList&lt;T&gt; support ([46bd646](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/46bd64615b71a403f9afde66b2d43916681265da))
* **pooled-list:** add PooledList&lt;T&gt; ref struct with full API ([c4b32b1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/c4b32b142b297e7f1727c33432844e7b64d4198e))
* **pooled-queue:** add HeapPooledQueue&lt;T&gt; ([3b376c7](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/3b376c7a07a6dbf5289a28631bd5fd9691a02e67))
* **pooled-queue:** add PooledQueue&lt;T&gt; ref struct ([ee8a64d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/ee8a64d0c6354d17870d3c175f77119b5f8ceeb3))
* **pooled-stack:** add HeapPooledStack&lt;T&gt; ([06a1e84](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/06a1e844346e3eda09dce52a02ba6bbe2c1f211f))
* **pooled-stack:** add PooledStack&lt;T&gt; ref struct ([013df97](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/013df976d651833f440dc458afb1fcf6fc0bd0a6))
* **ring-buffer:** add HeapRingBuffer&lt;T&gt; with IReadOnlyCollection support ([d308932](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/d3089324f07f383e1a818cb59278b7f8b63650dc))
* **ring-buffer:** add RingBuffer&lt;T&gt; ref struct with TryWrite/TryRead and enumerator ([317400c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/317400cabedb6b8371d31351d8d04c4170cd6311))
* **span-dictionary:** add HeapSpanDictionary&lt;TKey,TValue&gt; ([9761091](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/97610912d14d51e76c2b8baca9dd0167588bfb5b))
* **span-dictionary:** add SpanDictionary&lt;TKey,TValue&gt; with open addressing and enumerator ([63cae9c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/63cae9c606bdda06b326b2c3e0a6cdf7f42a3690))


### Performance

* **benchmarks:** add benchmarks for all collection types ([9923368](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/992336853f1c9d342ff072f70886b3887f3238f4))


### Documentation

* add collection reference pages ([c34690c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/c34690ccf0ffb8b08ade9ec79a2d6031102d75e0))
* add cookbook recipes ([aff38c2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/aff38c2f5a8816d0f0ca3ade42b42c728129fa67))
* add fixed-size-list, source generators, diagnostics, performance, and testing guides ([10ac794](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/10ac794ea2224a6f529adc19fdb867bcecba28ec))
* add implementation plan (32 tasks, 11 phases) ([c589a48](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/c589a48bbefc1811188992d3621931b259253987))
* add README and assets placeholder ([856a706](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/856a7066151dd1f4effcdb930e2d7e71dedb031f))
* add README, docs index, and getting started guide ([9d11bfe](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/9d11bfe45576452c74074d5e2107910ad75870ea))
* add ZeroAlloc.Collections design document ([1aff34d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Collections/commit/1aff34d4d6f73892f2fe7e59bb0b182f0012b3cf))
