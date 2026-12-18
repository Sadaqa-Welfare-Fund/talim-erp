// Internal SRM tool: never index, any environment, any host. robots.txt
// deliberately allows crawling — a Disallow would stop crawlers from
// fetching pages, so they would never see this header and could still index
// bare URLs discovered from external links.
export default defineEventHandler((event) => {
  setHeader(event, 'X-Robots-Tag', 'noindex, nofollow')
})
