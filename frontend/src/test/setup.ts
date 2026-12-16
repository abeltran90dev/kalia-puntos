import '@testing-library/jest-dom/vitest'
import 'vitest-axe/extend-expect'
import { configure } from '@testing-library/react'
import * as matchers from 'vitest-axe/matchers'
import { expect } from 'vitest'

expect.extend(matchers)

// Margen para findBy*/waitFor en equipos lentos o cargados (p. ej. justo después de compilar el backend):
// con el valor por defecto de 1 s, una corrida bajo carga dio falsos negativos.
configure({ asyncUtilTimeout: 5000 })
