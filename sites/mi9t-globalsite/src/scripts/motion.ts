import gsap from "gsap";
import { ScrollTrigger } from "gsap/ScrollTrigger";

let bound = false;

export function initMotion(): void {
  ScrollTrigger.getAll().forEach((trigger) => trigger.kill());
  gsap.killTweensOf("[data-phone], [data-reveal], [data-hero] > *");

  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  document.documentElement.classList.toggle("reduce-motion", reduce);
  if (reduce) return;

  gsap.registerPlugin(ScrollTrigger);

  const heroBits = document.querySelectorAll("[data-hero] > *");
  if (heroBits.length) {
    gsap.from(heroBits, {
      y: 16,
      opacity: 0,
      duration: 0.7,
      stagger: 0.07,
      ease: "power2.out",
      clearProps: "transform"
    });
  }

  const phone = document.querySelector("[data-phone]");
  if (phone) {
    gsap.from(phone, { y: 18, opacity: 0, duration: 0.9, ease: "power2.out", clearProps: "opacity" });
    gsap.to(phone, { y: -12, duration: 3.4, repeat: -1, yoyo: true, ease: "sine.inOut" });
  }

  document.querySelectorAll("[data-reveal]").forEach((element) => {
    gsap.from(element, {
      y: 22,
      opacity: 0,
      duration: 0.65,
      ease: "power2.out",
      scrollTrigger: { trigger: element, start: "top 90%" },
      clearProps: "transform"
    });
  });

  if (!bound) {
    bound = true;
    document.addEventListener("astro:before-swap", () => {
      ScrollTrigger.getAll().forEach((trigger) => trigger.kill());
    });
  }
}
