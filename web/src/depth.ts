/*
 * The Live picture is a small model: plates on the ground, blocks on the plates, and figures on the blocks.
 * CSS can tilt a page, but then the browser stretches the text like a photo and it gets blurry.
 * So only the shapes are drawn in 3D here. The text is placed on them and stays straight and sharp.
 */

import { createContext } from 'react'

export interface Point {
  x: number
  y: number
}

/** Left top, right top, right bottom, left bottom */
export type Corners = [Point, Point, Point, Point]

/** Turns a place in the model into a place on the screen: to the right, towards you, and up. */
export interface Look {
  (x: number, y: number, up: number): Point
  /** How far the model is turned, in radians */
  turn: number
  /** How near a place on the ground is to you. More is nearer. */
  near: (x: number, y: number) => number
}

/** How far the whole model is turned now, in radians. At 0 you see the front. */
export const Turn = createContext(0)

/** How steep the ground leans back. At 0 you look down on it from above, at 90 you see it from the side. */
const TILT = (60 * Math.PI) / 180
/** The model is a long row. From its side you look at it from lower down, or it would be too high for its place and get tiny. */
const SIDE_TILT = (80 * Math.PI) / 180
const tiltAt = (turn: number) => TILT + (SIDE_TILT - TILT) * (Math.hypot(Math.sin(turn), 0.1) - 0.1)
/** From how far you look at the model */
const DISTANCE = 2300

/** A block: how wide and deep it is, how high its title and one name are, and how far the busy one is lifted. */
export const WIDTH = 228
export const DEPTH = 62
export const HEAD = 64
export const ROW = 37
export const LIFT = 14
/** The highest figure on a block */
export const FIGURE = 66
export const PLATE = 9
/** How high the sign of the gate hangs */
export const GATE = { bottom: 84, top: 158 }

/** The view of everything that belongs to one spot. The result is measured from that spot. Middle is the point of the ground you look at, and the model turns around it. */
export function lookFrom(at: Point, middle: Point, turn = 0): Look {
  const [cos, sin, tilt] = [Math.cos(turn), Math.sin(turn), tiltAt(turn)]
  const near = (x: number, y: number) => (at.y + y - middle.y) * cos - (at.x + x - middle.x) * sin
  const look = (x: number, y: number, up: number) => {
    const right = (at.x + x - middle.x) * cos + (at.y + y - middle.y) * sin
    const down = near(x, y)
    const bigger = DISTANCE / (DISTANCE - down * Math.sin(tilt) - up * Math.cos(tilt))
    return {
      x: middle.x + right * bigger - at.x,
      y: middle.y + (down * Math.cos(tilt) - up * Math.sin(tilt)) * bigger - at.y,
    }
  }
  return Object.assign(look, { turn, near })
}

/** The same view, but 0 is higher up. */
export function raise(look: Look, by: number): Look {
  return Object.assign((x: number, y: number, up: number) => look(x, y, up + by), { turn: look.turn, near: look.near })
}

/** Things that stand side by side, the farthest first. What is drawn later covers what is behind it. */
export function farToNear<T extends { x: number; y: number; width: number }>(things: T[], middle: Point, turn: number): T[] {
  const away = DISTANCE * Math.sin(tiltAt(turn))
  const eye = { x: middle.x - away * Math.sin(turn), y: middle.y + away * Math.cos(turn) }
  const aside = (t: T) => Math.max(0, t.x - eye.x, eye.x - t.x - t.width)
  return things.toSorted((a, b) => aside(b) - aside(a) || Math.abs(b.y - eye.y) - Math.abs(a.y - eye.y))
}

/** Seen from behind, the corners go around the other way. */
export function facesYou(corners: Point[]): boolean {
  return corners.reduce((sum, p, i) => sum + p.x * corners[(i + 1) % corners.length].y - corners[(i + 1) % corners.length].x * p.y, 0) > 0
}

/**
 * Takes flat text along when the model turns: from where its surface is when you look straight at it to where it is now.
 * This is a flat change, so the browser draws the letters again and they stay sharp.
 */
export function follow(straight: Corners, now: Corners): string {
  const [a, b] = [straight, now].map(([leftTop, rightTop, rightBottom, leftBottom]) => ({
    x: (leftTop.x + rightTop.x + rightBottom.x + leftBottom.x) / 4,
    y: (leftTop.y + rightTop.y + rightBottom.y + leftBottom.y) / 4,
    across: { x: (rightTop.x + rightBottom.x - leftTop.x - leftBottom.x) / 2, y: (rightTop.y + rightBottom.y - leftTop.y - leftBottom.y) / 2 },
    down: { x: (leftBottom.x + rightBottom.x - leftTop.x - rightTop.x) / 2, y: (leftBottom.y + rightBottom.y - leftTop.y - rightTop.y) / 2 },
  }))
  const size = a.across.x * a.down.y - a.down.x * a.across.y
  const xx = (b.across.x * a.down.y - b.down.x * a.across.y) / size
  const xy = (b.down.x * a.across.x - b.across.x * a.down.x) / size
  const yx = (b.across.y * a.down.y - b.down.y * a.across.y) / size
  const yy = (b.down.y * a.across.x - b.across.y * a.down.x) / size
  return `matrix(${[xx, yx, xy, yy, b.x - xx * a.x - xy * a.y, b.y - yx * a.x - yy * a.y].map((n) => n.toFixed(5)).join()})`
}

/** A part of something that stands upright and faces you. */
export function upright(look: Look, y: number, [left, right]: [number, number], [top, bottom]: [number, number]): Corners {
  return [look(left, y, top), look(right, y, top), look(right, y, bottom), look(left, y, bottom)]
}

/** The same shape with round corners, as many short lines. */
export function round(corners: Corners, radius: number): Point[] {
  return corners.flatMap((corner, i) => {
    const start = towards(corner, corners[(i + 3) % 4], radius)
    const end = towards(corner, corners[(i + 1) % 4], radius)
    return [0, 0.2, 0.4, 0.6, 0.8, 1].map((t) => ({
      x: (1 - t) ** 2 * start.x + 2 * t * (1 - t) * corner.x + t ** 2 * end.x,
      y: (1 - t) ** 2 * start.y + 2 * t * (1 - t) * corner.y + t ** 2 * end.y,
    }))
  })
}

function towards(from: Point, to: Point, length: number): Point {
  // From the side a surface is very narrow, and then its corners are less round.
  const part = Math.min(0.5, length / (Math.hypot(to.x - from.x, to.y - from.y) || 1))
  return { x: from.x + (to.x - from.x) * part, y: from.y + (to.y - from.y) * part }
}

/** A circle that lies flat. The first half of it is always the one nearest to you. */
export function ring(look: Look, x: number, y: number, radius: number, up: number): Point[] {
  return Array.from({ length: 28 }, (_, i) => {
    const angle = (i / 28) * 2 * Math.PI + look.turn
    return look(x + radius * Math.cos(angle), y + radius * Math.sin(angle), up)
  })
}

export const toSvg = (points: Point[]) => points.map((p) => `${p.x.toFixed(2)},${p.y.toFixed(2)}`).join(' ')
export const toClip = (points: Point[]) => `polygon(${points.map((p) => `${p.x.toFixed(2)}px ${p.y.toFixed(2)}px`).join(', ')})`
