/// <reference types="vite/client" />
interface ImportMetaEnv {
  readonly VITE_TOKEN_JEFE_APLICACION?: string;
  readonly VITE_TOKEN_COORDINADOR_COSECHA?: string;
}
interface ImportMeta {
  readonly env: ImportMetaEnv;
}
