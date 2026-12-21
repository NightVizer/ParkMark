import { useEffect, useRef, useState } from 'react'
import { planHeight, planWidth } from '@/entities/parkingPlan'

type Point = { x: number; y: number }
type View = Point & { scale: number }
const center = { x: 0, y: 0 }
const maxScale = 3

function fitScale(element: HTMLElement) {
  return Math.min((element.clientWidth * 0.96) / planWidth, element.clientHeight / planHeight)
}

function offset(value: number, content: number, viewport: number) {
  const limit = Math.max(0, (content - viewport) / 2)
  return Math.min(limit, Math.max(-limit, value))
}

function move(element: HTMLElement, view: View, factor: number, from: Point, to: Point) {
  const scale = Math.min(maxScale, Math.max(fitScale(element), view.scale * factor))
  const ratio = scale / view.scale
  return {
    scale,
    x: offset(to.x + (view.x - from.x) * ratio, planWidth * scale, element.clientWidth),
    y: offset(to.y + (view.y - from.y) * ratio, planHeight * scale, element.clientHeight),
  }
}

function gesture(points: Map<number, Point>) {
  const [first, second = first] = points.values()
  return {
    x: (first.x + second.x) / 2,
    y: (first.y + second.y) / 2,
    distance: Math.hypot(second.x - first.x, second.y - first.y),
  }
}

function initialView(element: HTMLElement): View {
  const target = element.querySelector<HTMLElement>('[aria-current="location"]')
  if (!target) return { ...center, scale: fitScale(element) }

  element.scrollIntoView({ block: 'nearest' })
  const scale = 1.75
  const x = (planWidth - target.offsetWidth) / 2 - target.offsetLeft
  const y = (planHeight - target.offsetHeight) / 2 - target.offsetTop
  return {
    scale,
    x: offset(x * scale, planWidth * scale, element.clientWidth),
    y: offset(y * scale, planHeight * scale, element.clientHeight),
  }
}

export function useMapViewport(highlightedId?: string) {
  const viewport = useRef<HTMLDivElement>(null)
  const [view, setView] = useState<View>({ ...center, scale: 0.43 })

  function zoom(factor: number) {
    const element = viewport.current
    if (element) setView((v) => move(element, v, factor, center, center))
  }

  useEffect(() => {
    const element = viewport.current
    if (!element || !highlightedId) return
    const frame = requestAnimationFrame(() => setView(initialView(element)))
    return () => cancelAnimationFrame(frame)
  }, [highlightedId])

  useEffect(() => {
    const element = viewport.current
    if (!element) return
    const points = new Map<number, Point>()
    let dragging = false

    const resize = new ResizeObserver(() => setView(initialView(element)))
    resize.observe(element)

    const point = (event: MouseEvent) => {
      const rect = element.getBoundingClientRect()
      return {
        x: event.clientX - rect.left - rect.width / 2,
        y: event.clientY - rect.top - rect.height / 2,
      }
    }

    const wheel = (event: WheelEvent) => {
      event.preventDefault()
      const anchor = point(event)
      setView((v) => move(element, v, Math.exp(-event.deltaY * 0.002), anchor, anchor))
    }
    const start = (event: PointerEvent) => {
      if (event.button !== 0 || points.size >= 2) return
      dragging = points.size === 1
      points.set(event.pointerId, point(event))
      if (event.target instanceof Element) event.target.setPointerCapture(event.pointerId)
    }
    const drag = (event: PointerEvent) => {
      const previous = points.get(event.pointerId)
      if (!previous) return
      const next = point(event)
      if (!dragging && Math.hypot(next.x - previous.x, next.y - previous.y) < 5) return
      dragging = true
      const from = gesture(points)
      points.set(event.pointerId, next)
      const to = gesture(points)
      const factor = from.distance > 0 ? to.distance / from.distance : 1
      setView((v) => move(element, v, factor, from, to))
    }
    const end = (event: PointerEvent) => {
      points.delete(event.pointerId)
    }
    const preventDragClick = (event: MouseEvent) => {
      if (dragging && event.detail > 0) event.stopPropagation()
    }
    const focus = (event: FocusEvent) => {
      const target = event.target
      if (!(target instanceof HTMLElement) || !target.matches(':focus-visible')) return
      const bounds = element.getBoundingClientRect()
      const spot = target.getBoundingClientRect()
      if (
        spot.left < bounds.left ||
        spot.right > bounds.right ||
        spot.top < bounds.top ||
        spot.bottom > bounds.bottom
      ) {
        const anchor = {
          x: spot.left + (spot.width - bounds.width) / 2 - bounds.left,
          y: spot.top + (spot.height - bounds.height) / 2 - bounds.top,
        }
        setView((v) => move(element, v, 1, anchor, center))
      }
    }

    const controller = new AbortController()
    const { signal } = controller
    element.addEventListener('wheel', wheel, { passive: false, signal })
    element.addEventListener('pointerdown', start, { signal })
    element.addEventListener('pointermove', drag, { signal })
    element.addEventListener('pointerup', end, { signal })
    element.addEventListener('pointercancel', end, { signal })
    element.addEventListener('click', preventDragClick, { capture: true, signal })
    element.addEventListener('focusin', focus, { signal })
    return () => {
      controller.abort()
      resize.disconnect()
    }
  }, [])

  return { viewport, view, zoom }
}
