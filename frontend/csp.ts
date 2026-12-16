import type { Plugin } from 'vite'

/**
 * CSP del documento: solo recursos del mismo origen y sin scripts ni estilos en línea.
 * Se agrega solo en el build: el servidor de desarrollo de Vite inyecta scripts en línea (HMR).
 * Nota: frame-ancestors no tiene efecto en un <meta>; en producción debe ir también como
 * encabezado HTTP del servidor que sirva el sitio.
 */
export const POLITICA_CSP =
  "default-src 'self'; script-src 'self'; connect-src 'self'; style-src 'self'; frame-ancestors 'none'"

export function cspSoloEnBuild(): Plugin {
  return {
    name: 'kalia-csp',
    apply: 'build',
    transformIndexHtml: (html: string) =>
      html.replace(
        '<meta charset="UTF-8" />',
        `<meta charset="UTF-8" />\n    <meta http-equiv="Content-Security-Policy" content="${POLITICA_CSP}" />`,
      ),
  }
}
