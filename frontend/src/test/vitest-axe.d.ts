// vitest-axe 0.1 declara sus tipos en el namespace global `Vi` (Vitest < 1); aquí se conectan al módulo actual.
import 'vitest'
import type { AxeMatchers } from 'vitest-axe/matchers'

declare module 'vitest' {
  interface Assertion<T = unknown> extends AxeMatchers {}
  interface AsymmetricMatchersContaining extends AxeMatchers {}
}
