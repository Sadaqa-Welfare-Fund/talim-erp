// Version shown in AppVersionBadge. Deploy sets BUILD_SHA (Dockerfile ARG GIT_SHA = commit SHA);
// NUXT_APP_VERSION wins when set explicitly. Local dev has neither, so it falls back to 'dev'.
export default defineEventHandler(() => {
  const sha = process.env.BUILD_SHA?.trim()
  return {
    version: process.env.NUXT_APP_VERSION || (sha && sha !== 'dev' ? sha.slice(0, 7) : 'dev'),
  }
})
