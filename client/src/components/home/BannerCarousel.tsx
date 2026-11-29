import { useCallback, useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Pause, Play } from 'lucide-react'
import { bannerApi } from '@/api/endpoints'
import { fmt, S } from '@/i18n'
import { prefersReducedMotion } from '@/motion/profile'
import { cn } from '@/lib/utils'

/** Spec 26: advance every 4 s, at most 5 slides, slide 1 is the main call to action. */
export const SLIDE_MS = 4000
const MAX_SLIDES = 5

type Slide = { key: string; to: string; title?: string; sub?: string; imageUrl?: string }

const textSlides = (): Slide[] => [
  { key: 'bulk', to: '/shop/products', title: S.home.slideBulkTitle, sub: S.home.slideBulkSub },
  { key: 'moq', to: '/shop/products?maxMoq=49', title: S.home.slideLowMoqTitle, sub: S.home.slideLowMoqSub },
  { key: 'budget', to: '/shop/products?maxPrice=200', title: S.home.slideBudgetTitle, sub: S.home.slideBudgetSub },
]

const isExternal = (to: string) => /^https?:\/\//i.test(to)

/**
 * Auto-slide banner (FM-202). Swipe and scroll-snap work by hand; the next card peeks. It pauses on hover, keyboard focus, touch, while a sheet is open
 * (`paused`), when the tab is hidden and with the visible Pause button (WCAG 2.2.2). With reduced motion it starts paused.
 * Every slide is one link with real text; an admin banner image gets a text label for screen readers because its words are in the picture.
 */
export function BannerCarousel({ paused = false }: { paused?: boolean }) {
  const banners = useQuery({ queryKey: ['banners'], queryFn: bannerApi.list, staleTime: 5 * 60_000 })
  const slides: Slide[] = [
    ...textSlides(),
    ...(banners.data ?? []).map((b) => ({ key: `b${b.id}`, to: b.link || '/shop/products', imageUrl: b.imageUrl })),
  ].slice(0, MAX_SLIDES)

  const track = useRef<HTMLDivElement>(null)
  const [index, setIndex] = useState(0)
  const [playing, setPlaying] = useState(() => !prefersReducedMotion())
  const [hover, setHover] = useState(false)
  const [focus, setFocus] = useState(false)
  const [touch, setTouch] = useState(false)
  const [hidden, setHidden] = useState(() => typeof document !== 'undefined' && document.hidden)

  useEffect(() => {
    const onVisibility = () => setHidden(document.hidden)
    document.addEventListener('visibilitychange', onVisibility)
    return () => document.removeEventListener('visibilitychange', onVisibility)
  }, [])

  const go = useCallback((i: number) => {
    const el = track.current
    const target = el?.children[i] as HTMLElement | undefined
    if (!el || !target) return
    el.scrollTo({ left: target.offsetLeft - el.offsetLeft, behavior: prefersReducedMotion() ? 'auto' : 'smooth' })
  }, [])

  const running = playing && !paused && !hover && !focus && !touch && !hidden && slides.length > 1
  useEffect(() => {
    if (!running) return
    const t = window.setTimeout(() => go((index + 1) % slides.length), SLIDE_MS)
    return () => window.clearTimeout(t)
  }, [running, index, slides.length, go])

  // The slide nearest the left edge is the current one, whether it moved by itself or by a swipe.
  const onScroll = () => {
    const el = track.current
    if (!el) return
    let best = 0
    let distance = Infinity
    Array.from(el.children).forEach((child, i) => {
      const d = Math.abs((child as HTMLElement).offsetLeft - el.offsetLeft - el.scrollLeft)
      if (d < distance) [best, distance] = [i, d]
    })
    setIndex(best)
  }

  return (
    <section
      aria-roledescription="carousel"
      aria-label={S.home.banners}
      className="mt-4"
      onMouseEnter={() => setHover(true)}
      onMouseLeave={() => setHover(false)}
      onFocus={() => setFocus(true)}
      onBlur={(e) => !e.currentTarget.contains(e.relatedTarget as Node | null) && setFocus(false)}
      onTouchStart={() => setTouch(true)}
      onTouchEnd={() => setTouch(false)}
      onTouchCancel={() => setTouch(false)}
    >
      <div
        ref={track}
        onScroll={onScroll}
        aria-live={running ? 'off' : 'polite'}
        className="flex snap-x snap-mandatory gap-3 overflow-x-auto scroll-px-5 px-5 [scrollbar-width:none]"
      >
        {slides.map((s, i) => {
          const body = s.imageUrl ? (
            <>
              <img src={s.imageUrl} alt="" loading={i === 0 ? 'eager' : 'lazy'} className="size-full object-cover" />
              <span className="sr-only">{S.home.bannerOffer}</span>
            </>
          ) : (
            <span className="flex h-full flex-col justify-end gap-1 p-5">
              <span className="text-balance text-xl font-semibold leading-tight tracking-[-0.01em]">{s.title}</span>
              <span className="text-sm opacity-80">{s.sub}</span>
            </span>
          )
          const cls = cn(
            'press block aspect-[2/1] w-full overflow-hidden rounded-[20px]',
            s.imageUrl ? 'bg-soft' : i === 0 ? 'bg-ink text-background' : 'border border-line bg-surface text-ink',
          )
          const label = fmt(S.home.bannerSlide, { n: i + 1, total: slides.length })
          return (
            <div key={s.key} role="group" aria-roledescription="slide" aria-label={label} className="w-[88%] shrink-0 snap-start">
              {isExternal(s.to) ? (
                <a href={s.to} rel="noopener noreferrer" className={cls}>{body}</a>
              ) : (
                <Link to={s.to} viewTransition className={cls}>{body}</Link>
              )}
            </div>
          )
        })}
      </div>

      {slides.length > 1 && (
        <div className="mt-2.5 flex items-center justify-center gap-1 px-5">
          {slides.map((s, i) => (
            <button
              key={s.key}
              type="button"
              onClick={() => go(i)}
              aria-label={fmt(S.home.bannerSlide, { n: i + 1, total: slides.length })}
              aria-current={i === index ? 'true' : undefined}
              className="flex size-6 items-center justify-center"
            >
              <span className={cn('block h-1.5 rounded-full transition-all', i === index ? 'w-4 bg-ink' : 'w-1.5 bg-line')} aria-hidden />
            </button>
          ))}
          <button
            type="button"
            onClick={() => setPlaying((p) => !p)}
            aria-label={playing ? S.home.bannerPause : S.home.bannerPlay}
            aria-pressed={!playing}
            className="press ml-2 flex size-11 items-center justify-center rounded-full border border-line bg-surface"
          >
            {playing ? <Pause className="size-4" aria-hidden /> : <Play className="size-4" aria-hidden />}
          </button>
        </div>
      )}
    </section>
  )
}
