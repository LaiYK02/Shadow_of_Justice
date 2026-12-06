"""Build an editable, skinned low-poly character in Blender.

Run from Blender's Scripting workspace to create the model in a new scene.
Run with Blender --background --python to save the model, FBX and previews.
"""

import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Quaternion, Vector


# Blender coordinates in metres. The soles sit at Z = 0 and the face points -Y.
PALETTE = {
    "Uniform": "263E56", "Collar": "182C40", "Seams": "536B7D",
    "Trousers": "27313C", "Cargo pockets": "35424D", "Boot leather": "202A31",
    "Rubber": "151B22", "Belt": "18252D", "Webbing": "3C4C55",
    "Radio display": "70A6A6", "Skin": "C8845D", "Inner ear": "AB634C",
    "Hair": "292023", "Iris": "3A2522", "Eye whites": "F3DED1",
    "Lips": "A55E50", "Lip crease": "73423D", "Gold": "D5A968",
    "Cap band": "344C60", "Hardware": "8B9DA6",
}


def linear_color(hex_color):
    channels = [int(hex_color[index:index + 2], 16) / 255 for index in (0, 2, 4)]
    return tuple(
        channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4
        for channel in channels
    )


def make_material(name, hex_color, roughness=0.76, metallic=0):
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*linear_color(hex_color), 1)
    if material.node_tree is None:
        material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = material.diffuse_color
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    return material


def ring_faces(count, sides, caps=True):
    faces = []
    if caps:
        faces.append(tuple(reversed(range(sides))))
    for row in range(count - 1):
        for index in range(sides):
            current = row * sides + index
            following = row * sides + (index + 1) % sides
            faces.append((current, following, following + sides, current + sides))
    if caps:
        faces.append(tuple(range((count - 1) * sides, count * sides)))
    return faces


def signed_power(value, power):
    return math.copysign(abs(value) ** power, value)


class Officer:
    def __init__(self, scene):
        self.scene = scene
        self.root = self.collection("Fellow Officer", scene.collection)
        self.body = self.collection("01  Uniform and body", self.root)
        self.face = self.collection("02  Face and hair", self.root)
        self.gear = self.collection("03  Cap and equipment", self.root)
        self.studio = self.collection("Preview studio", scene.collection)
        self.meshes = []
        self.materials = {
            name: make_material(
                name, color, roughness=0.43 if name in ("Gold", "Hardware") else 0.79,
                metallic=0.38 if name == "Gold" else 0,
            )
            for name, color in PALETTE.items()
        }

    @staticmethod
    def collection(name, parent):
        collection = bpy.data.collections.new(name)
        parent.children.link(collection)
        return collection

    def mesh(self, name, vertices, faces, color, weights, collection):
        data = bpy.data.meshes.new(name)
        data.from_pydata(vertices, [], faces)
        data.update()

        # Correct the winding for mirrored pieces while keeping flat shading.
        edit = bmesh.new()
        edit.from_mesh(data)
        bmesh.ops.recalc_face_normals(edit, faces=list(edit.faces))
        edit.to_mesh(data)
        edit.free()

        obj = bpy.data.objects.new(name, data)
        collection.objects.link(obj)
        data.materials.append(self.materials[color])
        if isinstance(weights, str):
            obj.vertex_groups.new(name=weights).add(list(range(len(vertices))), 1.0, "REPLACE")
        else:
            groups = {}
            for index, influences in enumerate(weights):
                for bone, weight in influences.items():
                    if weight:
                        if bone not in groups:
                            groups[bone] = obj.vertex_groups.new(name=bone)
                        groups[bone].add([index], weight, "REPLACE")
        self.meshes.append(obj)
        return obj

    def vertical(self, name, rings, color, weights, collection, sides=12, power=0.79):
        """Make an editable set of horizontal rings (height, X, Y, half-width, half-depth)."""
        vertices = []
        for z, x, y, width, depth in rings:
            for index in range(sides):
                angle = math.tau * index / sides
                vertices.append((
                    x + width * signed_power(math.sin(angle), power),
                    y - depth * signed_power(math.cos(angle), power),
                    z,
                ))
        if not isinstance(weights, str):
            weights = [influences for influences in weights for _ in range(sides)]
        return self.mesh(name, vertices, ring_faces(len(rings), sides), color, weights, collection)

    def horizontal(self, name, rings, side, color, weights, collection, sides=10):
        """Make rings perpendicular to an outstretched arm."""
        vertices = [
            (side * x, y - depth * math.cos(angle), z + height * math.sin(angle))
            for x, y, z, depth, height in rings
            for angle in (math.tau * index / sides for index in range(sides))
        ]
        if not isinstance(weights, str):
            weights = [influences for influences in weights for _ in range(sides)]
        return self.mesh(name, vertices, ring_faces(len(rings), sides), color, weights, collection)

    def slab(self, name, outline, thickness, color, bone, collection):
        """Give a drawn front-facing outline enough thickness to catch light."""
        back = [(x, y + thickness, z) for x, y, z in outline]
        return self.mesh(
            name, outline + back, ring_faces(2, len(outline)), color, bone, collection,
        )

    def box(self, name, center, size, color, bone, collection, bevel=0.004):
        x, y, z = center
        width, depth, height = (value / 2 for value in size)
        bevel = min(bevel, width * 0.49, depth * 0.49, height * 0.49)
        outline = [
            (-width + bevel, -depth), (width - bevel, -depth),
            (width, -depth + bevel), (width, depth - bevel),
            (width - bevel, depth), (-width + bevel, depth),
            (-width, depth - bevel), (-width, -depth + bevel),
        ]
        vertices = []
        for height_offset, inset in (
            (-height, bevel), (-height + bevel, 0), (height - bevel, 0), (height, bevel),
        ):
            for dx, dy in outline:
                vertices.append((
                    x + dx * (width - inset) / width,
                    y + dy * (depth - inset) / depth,
                    z + height_offset,
                ))
        return self.mesh(name, vertices, ring_faces(4, 8), color, bone, collection)

    def uniform(self):
        body, gear = self.body, self.gear
        self.vertical("Shirt", [
            (.989, 0, .006, .158, .101), (1.066, 0, .004, .157, .106),
            (1.183, 0, .005, .166, .108), (1.311, 0, .006, .188, .116),
            (1.411, 0, .005, .208, .111), (1.469, 0, .009, .200, .087),
            (1.512, 0, .003, .075, .061),
        ], "Uniform", [
            {"Hips": .8, "Spine": .2}, {"Hips": .3, "Spine": .7}, {"Spine": 1},
            {"Spine": .25, "Chest": .75}, {"Chest": 1}, {"Chest": 1}, {"Chest": 1},
        ], body)
        self.trousers()
        self.vertical("Duty belt", [
            (.976, 0, .004, .166, .106), (.982, 0, .004, .173, .112),
            (1.029, 0, .004, .170, .113), (1.035, 0, .004, .166, .107),
        ], "Belt", "Hips", gear)
        self.box("Belt buckle", (0, -.112, 1.006), (.061, .024, .043), "Hardware", "Hips", gear)
        self.box("Buckle inset", (0, -.125, 1.006), (.040, .008, .023), "Belt", "Hips", gear)

        self.slab("Shirt placket", [
            (-.010, -.116, 1.087), (.010, -.116, 1.087), (.010, -.118, 1.314),
            (.010, -.095, 1.468), (-.010, -.095, 1.468), (-.010, -.118, 1.314),
        ], .012, "Collar", "Chest", body)
        for side, suffix in ((1, "L"), (-1, "R")):
            self.slab(f"Collar.{suffix}", [
                (side * .014, -.090, 1.475), (side * .061, -.054, 1.519),
                (side * .090, -.076, 1.477), (side * .066, -.107, 1.417),
            ], .019, "Collar", "Chest", body)
            x = side * .101
            self.slab(f"Chest pocket.{suffix}", [
                (x - .047, -.109, 1.365), (x + .047, -.101, 1.365),
                (x + .041, -.106, 1.279), (x, -.111, 1.268),
                (x - .042, -.112, 1.279),
            ], .014, "Collar", "Chest", body)
            self.box(f"Pocket flap.{suffix}", (x, -.113, 1.359), (.091, .017, .023),
                     "Seams", "Chest", body)
            self.limbs(side, suffix)
        self.badge("Chest shield", (-.106, -.128, 1.414), .036, .046, "Chest")
        self.box("Name bar", (.105, -.123, 1.405), (.068, .012, .016), "Hardware", "Chest", gear)
        self.box("Shoulder radio", (.155, -.074, 1.468), (.043, .032, .072), "Rubber", "Chest", gear)
        self.box("Radio antenna", (.168, -.070, 1.520), (.009, .009, .052), "Rubber", "Chest", gear)
        self.box("Radio indicator", (.154, -.092, 1.480), (.025, .006, .010),
                 "Radio display", "Chest", gear)
        self.box("Belt utility pouch", (-.160, -.054, .978), (.061, .086, .099), "Webbing", "Hips", gear)
        self.box("Pouch flap", (-.161, -.102, 1.003), (.062, .020, .034), "Belt", "Hips", gear)
        for index, z in enumerate((1.129, 1.213, 1.300, 1.389)):
            self.box(f"Shirt button {index + 1}", (0, -.122, z), (.010, .006, .010),
                     "Seams", "Chest", body, bevel=.002)

    def limbs(self, side, suffix):
        body, gear = self.body, self.gear
        upper_arm, forearm, hand = (f"{name}.{suffix}" for name in ("UpperArm", "LowerArm", "Hand"))
        thigh, shin, foot, toe = (f"{name}.{suffix}" for name in ("UpperLeg", "LowerLeg", "Foot", "Toes"))

        self.horizontal(f"Short sleeve.{suffix}", [
            (.156, .007, 1.424, .074, .056), (.211, .009, 1.442, .076, .065),
            (.259, .008, 1.449, .071, .068), (.338, .005, 1.445, .059, .060),
            (.354, .005, 1.444, .060, .060),
        ], side, "Uniform", [
            {"Chest": .65, upper_arm: .35}, {"Chest": .15, upper_arm: .85},
            {upper_arm: 1}, {upper_arm: 1}, {upper_arm: 1},
        ], body)
        self.horizontal(f"Sleeve hem.{suffix}", [
            (.337, .005, 1.445, .060, .061), (.351, .005, 1.444, .061, .061),
        ], side, "Collar", upper_arm, body)
        self.horizontal(f"Arm.{suffix}", [
            (.317, .005, 1.446, .055, .052), (.367, .006, 1.445, .049, .048),
            (.387, .008, 1.444, .044, .040), (.405, .008, 1.443, .045, .040),
            (.429, .006, 1.442, .050, .044), (.478, .001, 1.441, .048, .037),
            (.554, -.002, 1.437, .035, .030), (.578, -.003, 1.435, .031, .026),
            (.592, -.003, 1.435, .032, .027),
        ], side, "Skin", [
            {upper_arm: 1}, {upper_arm: 1}, {upper_arm: .72, forearm: .28},
            {upper_arm: .26, forearm: .74}, {forearm: 1}, {forearm: 1}, {forearm: 1},
            {forearm: .70, hand: .30}, {forearm: .20, hand: .80},
        ], body)
        self.horizontal(f"Hand.{suffix}", [
            (.581, -.005, 1.435, .032, .026), (.615, -.006, 1.435, .039, .026),
            (.651, -.009, 1.433, .033, .022), (.686, -.012, 1.431, .023, .013),
            (.694, -.016, 1.429, .012, .007),
        ], side, "Skin", hand, body, sides=8)
        self.horizontal(f"Thumb.{suffix}", [
            (.595, -.029, 1.432, .018, .019), (.615, -.045, 1.424, .018, .015),
            (.640, -.055, 1.420, .010, .009), (.647, -.054, 1.420, .006, .006),
        ], side, "Skin", hand, body, sides=8)

        self.box(f"Cargo pocket.{suffix}", (side * .161, -.003, .733), (.055, .105, .148),
                 "Cargo pockets", thigh, body, bevel=.011)
        self.box(f"Cargo flap.{suffix}", (side * .171, -.004, .798), (.046, .114, .036),
                 "Trousers", thigh, body, bevel=.007)
        for label, rings, material in (
            ("Outsole", [
                (.000, side * .114, -.058, .063, .125),
                (.009, side * .114, -.062, .070, .131),
                (.029, side * .114, -.060, .070, .131),
            ], "Rubber"),
            ("Laced boot", [
                (.024, side * .114, -.059, .068, .128),
                (.071, side * .114, -.059, .065, .125),
                (.110, side * .114, -.032, .061, .089),
                (.161, side * .114, .009, .060, .063),
                (.209, side * .113, .011, .058, .058),
            ], "Boot leather"),
        ):
            boot = self.vertical(f"{label}.{suffix}", rings, material, foot, body, power=.63)
            self.weight_boot(boot, foot, toe, shin)
        for index in range(3):
            self.box(f"Lacing {index + 1}.{suffix}",
                     (side * .114, -.103 + index * .012, .112 + index * .015),
                     (.055, .009, .007), "Webbing", foot, body, bevel=.002)

    def trousers(self):
        rings = [
            (.152, .114, .008, .057, .058, 1), (.205, .113, .009, .063, .060, 1),
            (.360, .107, .013, .071, .073, 1), (.480, .103, .002, .073, .074, 1),
            (.525, .102, -.008, .080, .077, .67), (.565, .101, -.008, .081, .080, .22),
            (.658, .099, .007, .085, .086, 0), (.779, .094, .011, .090, .096, 0),
        ]
        top_of_leg = [
            (.084, -.100, .880), (.138, -.080, .886), (.176, -.024, .895),
            (.176, .041, .895), (.140, .092, .887), (.081, .113, .884),
            (.036, .099, .868), (0, .043, .830), (0, -.042, .830), (.034, -.090, .866),
        ]
        vertices, faces, weights = [], [], []
        crotch = {}
        top_loops = {}
        for side, suffix in ((1, "L"), (-1, "R")):
            thigh, shin = f"UpperLeg.{suffix}", f"LowerLeg.{suffix}"
            start = len(vertices)
            for z, x, y, width, depth, shin_weight in rings:
                for index in range(10):
                    angle = math.tau * index / 10
                    vertices.append((side * (x + width * signed_power(math.sin(angle), .79)),
                                     y - depth * signed_power(math.cos(angle), .79), z))
                    weights.append({shin: shin_weight, thigh: 1 - shin_weight})
            for face in ring_faces(len(rings), 10)[:-1]:
                faces.append(tuple(start + index for index in face))
            top_indices = []
            for index, (x, y, z) in enumerate(top_of_leg):
                if index in crotch:
                    top_indices.append(crotch[index])
                    continue
                top_indices.append(len(vertices))
                vertices.append((side * x, y, z))
                if index in (7, 8):
                    crotch[index] = top_indices[-1]
                    weights.append({"Hips": .78, "UpperLeg.L": .11, "UpperLeg.R": .11})
                else:
                    weights.append({"Hips": .57, thigh: .43})
            last_ring = start + (len(rings) - 1) * 10
            for index in range(10):
                next_index = (index + 1) % 10
                faces.append((last_ring + index, last_ring + next_index,
                              top_indices[next_index], top_indices[index]))
            top_loops[suffix] = top_indices

        left, right = top_loops["L"], top_loops["R"]
        hip_ring = [left[index] for index in (8, 9, 0, 1, 2, 3, 4, 5, 6, 7)]
        hip_ring += [right[index] for index in (6, 5, 4, 3, 2, 1, 0, 9)]
        waist_outline = [
            (vertices[index][0], -.104 if index == crotch[8] else
             .114 if index == crotch[7] else vertices[index][1])
            for index in hip_ring
        ]
        for z, scale in ((.946, 1), (1.007, .92)):
            waist_ring = list(range(len(vertices), len(vertices) + len(hip_ring)))
            vertices.extend((x * scale, y * scale, z) for x, y in waist_outline)
            weights.extend({"Hips": 1} for _ in waist_ring)
            for index, current in enumerate(hip_ring):
                following = (index + 1) % len(hip_ring)
                faces.append((current, hip_ring[following], waist_ring[following], waist_ring[index]))
            hip_ring = waist_ring
        faces.append(tuple(hip_ring))
        self.mesh("Trousers", vertices, faces, "Trousers", weights, self.body)

    @staticmethod
    def weight_boot(obj, foot, toe, shin):
        toe_group = obj.vertex_groups.new(name=toe)
        shin_group = obj.vertex_groups.new(name=shin)
        for vertex in obj.data.vertices:
            toe_weight = min(.86, max(0, (-vertex.co.y - .082) / .104))
            shin_weight = min(.88, max(0, (vertex.co.z - .110) / .111))
            obj.vertex_groups[foot].add([vertex.index], 1 - toe_weight - shin_weight, "REPLACE")
            if toe_weight:
                toe_group.add([vertex.index], toe_weight, "REPLACE")
            if shin_weight:
                shin_group.add([vertex.index], shin_weight, "REPLACE")

    def badge(self, name, center, width, height, bone):
        x, y, z = center
        shield = [(-.50, .38), (-.21, .46), (0, .54), (.21, .46),
                  (.50, .38), (.43, -.16), (0, -.51), (-.43, -.16)]
        self.slab(name, [(x + dx * width, y, z + dz * height) for dx, dz in shield],
                  .009, "Gold", bone, self.gear)
        self.slab(f"{name} inset", [
            (x, y - .002, z + height * .25), (x + width * .21, y - .002, z),
            (x, y - .002, z - height * .27), (x - width * .21, y - .002, z),
        ], .004, "Collar", bone, self.gear)

    def head(self):
        self.vertical("Neck", [
            (1.460, 0, .010, .060, .056), (1.506, 0, .010, .059, .054),
            (1.567, 0, .008, .056, .057), (1.618, 0, .007, .067, .060),
        ], "Skin", [{"Chest": 1}, {"Chest": .36, "Neck": .64}, {"Neck": 1},
                    {"Neck": .48, "Head": .52}], self.body)

        # Each row defines the centre of the face, cheek planes, temple and skull.
        # Use one half of the outline so the facial landmarks line up exactly.
        rows = [
            (1.579, .041, -.054, -.041, .047),
            (1.600, .069, -.090, -.066, .069),
            (1.631, .088, -.101, -.077, .086),
            (1.664, .096, -.100, -.083, .099),
            (1.697, .104, -.101, -.094, .103),
            (1.728, .106, -.095, -.095, .108),
            (1.761, .108, -.100, -.091, .112),
            (1.797, .103, -.098, -.087, .110),
            (1.833, .093, -.087, -.075, .098),
            (1.856, .067, -.057, -.047, .076),
        ]
        vertices = []
        for z, width, front, cheek, back in rows:
            outline = [
                (0, front), (.27, front + .001), (.59, cheek),
                (.86, cheek + .025), (1, -.012), (.94, back * .53),
                (.65, back * .88), (.32, back), (0, back * 1.03),
            ]
            outline += [(-x, y) for x, y in reversed(outline[1:-1])]
            vertices.extend((x * width, y, z) for x, y in outline)
        self.mesh("Face and head", vertices, ring_faces(len(rows), 16), "Skin", "Head", self.face)

        nose = [
            (0, -.103, 1.765), (-.011, -.099, 1.749), (.011, -.099, 1.749),
            (0, -.123, 1.719), (-.020, -.097, 1.691), (.020, -.097, 1.691),
            (-.014, -.116, 1.687), (.014, -.116, 1.687),
            (0, -.137, 1.695), (0, -.109, 1.679),
            (0, -.089, 1.713),
        ]
        nose_faces = [(0, 1, 3), (0, 3, 2), (1, 4, 3), (2, 3, 5), (3, 4, 6),
                      (3, 6, 8), (3, 8, 7), (3, 7, 5), (6, 9, 8), (8, 9, 7),
                      (4, 9, 6), (7, 9, 5), (0, 10, 1), (1, 10, 4), (4, 10, 9),
                      (9, 10, 5), (5, 10, 2), (2, 10, 0)]
        self.mesh("Nose bridge and tip", nose, nose_faces, "Skin", "Head", self.face)
        lower_lip = [
            (-.030, -.096, 1.647), (-.016, -.104, 1.646), (0, -.107, 1.646),
            (.018, -.104, 1.648), (.030, -.096, 1.651), (.014, -.104, 1.638),
            (0, -.106, 1.636), (-.015, -.104, 1.639),
        ]
        self.slab("Lower lip", [(x, y - .0025, z) for x, y, z in lower_lip],
                  .010, "Lips", "Head", self.face)
        mouth_line = [
            (-.030, -.097, 1.648), (-.012, -.106, 1.652), (0, -.108, 1.650),
            (.013, -.106, 1.653), (.030, -.097, 1.652), (.012, -.106, 1.647),
            (0, -.108, 1.645), (-.016, -.106, 1.646),
        ]
        self.slab("Mouth line", [(x, y - .003, z) for x, y, z in mouth_line],
                  .010, "Lip crease", "Head", self.face)

        for side, suffix in ((1, "L"), (-1, "R")):
            self.eye(side, suffix)
            self.vertical(f"Ear.{suffix}", [
                (1.657, side * .102, .004, .010, .015),
                (1.674, side * .110, .003, .017, .020),
                (1.720, side * .111, .003, .017, .022),
                (1.743, side * .103, .006, .009, .014),
            ], "Skin", "Head", self.face, sides=8)
            self.slab(f"Inner ear.{suffix}", [
                (side * .112, -.017, 1.726), (side * .123, -.012, 1.718),
                (side * .119, -.019, 1.683), (side * .111, -.021, 1.690),
            ], .006, "Inner ear", "Head", self.face)

        self.hair()
        self.cap()

    def eye(self, side, suffix):
        center_x, center_z = .049, 1.730

        def coordinates(outline, scale=1, front=0):
            return [
                (side * (center_x + scale * dx), -.104 + dx * .48 - front, center_z + scale * dz)
                for dx, dz in outline
            ]

        almond = [(-.024, -.002), (-.014, .007), (.003, .010),
                  (.016, .007), (.025, .002), (.014, -.006), (-.007, -.008)]
        self.slab(f"Eyelids.{suffix}", coordinates(almond, .99), .015, "Hair", "Head", self.face)
        self.slab(f"Eye white.{suffix}", coordinates(almond, .85, .002), .007,
                  "Eye whites", "Head", self.face)
        iris = [(.008 * math.sin(angle), .007 * math.cos(angle))
                for angle in (math.tau * index / 8 for index in range(8))]
        self.slab(f"Iris.{suffix}", coordinates(iris, 1, .004), .004, "Iris", "Head", self.face)
        self.box(f"Catchlight.{suffix}", (side * center_x - .003, -.110, center_z + .003),
                 (.0035, .002, .0035), "Eye whites", "Head", self.face, bevel=.0005)
        eyebrow = [
            (side * .024, -.103, 1.751), (side * .036, -.101, 1.765),
            (side * .059, -.096, 1.765), (side * .078, -.082, 1.755),
            (side * .065, -.091, 1.755), (side * .037, -.102, 1.754),
        ]
        self.slab(f"Eyebrow.{suffix}", [(x, y - .005, z) for x, y, z in eyebrow],
                  .019, "Hair", "Head", self.face)

    def hair(self):
        sides = 16
        hairline = [1.801, 1.811, 1.802, 1.787, 1.723, 1.735, 1.687, 1.676,
                    1.677, 1.679, 1.688, 1.736, 1.731, 1.791, 1.803, 1.796]
        vertices = []
        for ring in range(3):
            for index, bottom_z in enumerate(hairline):
                angle = math.tau * index / sides
                width, depth = ((.112, .110), (.110, .111), (.072, .083))[ring]
                if ring == 0 and index in (3, 13):
                    depth = .116
                z = (bottom_z, max(bottom_z + .029, 1.810), 1.871)[ring]
                vertices.append((
                    width * signed_power(math.sin(angle), .87),
                    .009 - depth * signed_power(math.cos(angle), .86),
                    z,
                ))
        hair_faces = ring_faces(3, sides, caps=False)
        hair_faces.append(tuple(range(2 * sides, 3 * sides)))
        self.mesh("Cropped hair", vertices, hair_faces, "Hair", "Head", self.face)

    def cap(self):
        self.vertical("Cap crown", [
            (1.824, 0, .008, .105, .098), (1.851, 0, .008, .110, .102),
            (1.883, 0, .009, .117, .111), (1.897, 0, .011, .103, .099),
            (1.903, 0, .012, .075, .075),
        ], "Collar", "Head", self.gear, sides=16, power=.88)
        self.vertical("Cap band", [
            (1.822, 0, .007, .106, .100), (1.831, 0, .007, .110, .102),
            (1.853, 0, .007, .112, .106),
        ], "Cap band", "Head", self.gear, sides=16, power=.88)
        rim = [(-.095, -.057, 1.835), (-.100, -.089, 1.826), (-.078, -.133, 1.804),
               (-.039, -.153, 1.795), (0, -.160, 1.793), (.039, -.153, 1.795),
               (.078, -.133, 1.804), (.100, -.089, 1.826), (.095, -.057, 1.835),
               (.061, -.089, 1.838), (0, -.096, 1.840), (-.061, -.089, 1.838)]
        visor_vertices = rim + [(x * .996, y, z - .008) for x, y, z in rim]
        self.mesh("Cap visor", visor_vertices, ring_faces(2, len(rim)), "Belt", "Head", self.gear)
        self.badge("Cap shield", (0, -.107, 1.861), .032, .038, "Head")

    def rig(self):
        armature = bpy.data.armatures.new("Fellow Officer skeleton")
        rig = bpy.data.objects.new("FellowOfficer", armature)
        self.root.objects.link(rig)
        rig.show_in_front = True
        armature.display_type = "STICK"
        bpy.context.view_layer.objects.active = rig
        rig.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")

        def bone(name, head, tail, parent=None, connected=False):
            item = armature.edit_bones.new(name)
            item.head = head
            item.tail = tail
            if parent:
                item.parent = armature.edit_bones[parent]
                item.use_connect = connected
            return item

        bone("Root", (0, 0, 0), (0, 0, .11)).use_deform = False
        bone("Hips", (0, .009, .935), (0, .009, 1.078), "Root")
        bone("Spine", (0, .009, 1.078), (0, .009, 1.284), "Hips", True)
        bone("Chest", (0, .009, 1.284), (0, .009, 1.475), "Spine", True)
        bone("Neck", (0, .009, 1.475), (0, .008, 1.582), "Chest", True)
        bone("Head", (0, .008, 1.582), (0, .008, 1.861), "Neck", True)
        for side, suffix in ((1, "L"), (-1, "R")):
            shoulder, elbow, wrist, palm = [(side * x, .006, 1.441) for x in (.207, .395, .583, .685)]
            hip = (side * .090, .008, .921)
            knee = (side * .103, -.008, .542)
            ankle = (side * .114, .010, .158)
            ball = (side * .114, -.100, .054)
            tip = (side * .114, -.175, .042)
            bone(f"Shoulder.{suffix}", (side * .036, .007, 1.442), shoulder, "Chest")
            bone(f"UpperArm.{suffix}", shoulder, elbow, f"Shoulder.{suffix}", True)
            bone(f"LowerArm.{suffix}", elbow, wrist, f"UpperArm.{suffix}", True)
            bone(f"Hand.{suffix}", wrist, palm, f"LowerArm.{suffix}", True)
            bone(f"UpperLeg.{suffix}", hip, knee, "Hips")
            bone(f"LowerLeg.{suffix}", knee, ankle, f"UpperLeg.{suffix}", True)
            bone(f"Foot.{suffix}", ankle, ball, f"LowerLeg.{suffix}", True)
            bone(f"Toes.{suffix}", ball, tip, f"Foot.{suffix}", True)
        bpy.ops.object.mode_set(mode="OBJECT")
        for obj in self.meshes:
            obj.parent = rig
            modifier = obj.modifiers.new("Fellow Officer skinning", "ARMATURE")
            modifier.object = rig
        rig["Rest pose"] = "T-pose"
        rig["Source scale"] = "1 Blender unit = 1 metre"
        return rig


def create_scene():
    if bpy.app.background:
        scene = bpy.context.scene
        for obj in list(scene.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        for collection in list(scene.collection.children):
            scene.collection.children.unlink(collection)
        scene.name = "Fellow Officer"
    else:
        scene = bpy.data.scenes.new("Fellow Officer")
        bpy.context.window.scene = scene
    scene.unit_settings.system = "METRIC"
    return scene


def aim_at(obj, target):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat("-Z", "Y").to_euler()


def set_up_preview(officer):
    scene = officer.scene
    studio = officer.studio
    scene.world = bpy.data.worlds.new("Officer studio")
    if scene.world.node_tree is None:
        scene.world.use_nodes = True
    background = scene.world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value = (*linear_color("8397B1"), 1)
    background.inputs["Strength"].default_value = .4

    material = make_material("Studio floor", "303F4C")
    data = bpy.data.meshes.new("Studio floor")
    data.from_pydata([(-200, -200, -.002), (200, -200, -.002),
                      (200, 200, -.002), (-200, 200, -.002)], [], [(0, 1, 2, 3)])
    data.materials.append(material)
    plane = bpy.data.objects.new("Studio floor", data)
    studio.objects.link(plane)

    for name, location, target, power, size, color in (
        ("Soft key", (-3.1, -4, 5.3), (0, 0, 1.15), 470, 3.6, (1.0, .89, .79)),
        ("Face fill", (2.5, -3.2, 2.9), (0, 0, 1.30), 245, 3.3, (.77, .87, 1.0)),
        ("Cool rim", (1.6, 2.5, 4.0), (0, 0, 1.32), 615, 2.7, (.60, .79, 1.0)),
        ("Eye fill", (0, -1.5, 1.50), (0, 0, 1.75), 16, 1.1, (1.0, .93, .87)),
    ):
        light = bpy.data.lights.new(name, "AREA")
        light.energy, light.size, light.color = power, size, color
        obj = bpy.data.objects.new(name, light)
        studio.objects.link(obj)
        obj.location = location
        aim_at(obj, target)

    def camera(name, location, target, size):
        data = bpy.data.cameras.new(name)
        data.type = "ORTHO"
        data.ortho_scale = size
        obj = bpy.data.objects.new(name, data)
        studio.objects.link(obj)
        obj.location = location
        aim_at(obj, target)
        return obj

    scene.camera = camera("Full character", (2.65, -6, 2.43), (0, 0, .97), 2.19)
    portrait = camera("Face close-up", (-.72, -3.7, 1.90), (0, -.015, 1.675), .57)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"
    scene.render.resolution_x = 900
    scene.render.resolution_y = 1040
    scene.render.resolution_percentage = 100
    for obj in studio.objects:
        obj.hide_set(True)
    return portrait


def set_viewport():
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type != "VIEW_3D":
                continue
            space = area.spaces.active
            space.shading.color_type = "MATERIAL"
            space.overlay.show_floor = False
            space.overlay.show_axis_x = False
            space.overlay.show_axis_y = False
            space.region_3d.view_distance = 3.05
            space.region_3d.view_location = (0, 0, .96)
            space.region_3d.view_rotation = Vector((1.65, -6, 1.3)).to_track_quat("Z", "Y")
            space.region_3d.view_perspective = "ORTHO"


def rotate_bone(rig, name, axis, degrees):
    pose_bone = rig.pose.bones[name]
    rest_axis = pose_bone.bone.matrix_local.to_quaternion().inverted() @ Vector(axis)
    pose_bone.rotation_mode = "QUATERNION"
    pose_bone.rotation_quaternion = Quaternion(rest_axis, math.radians(degrees))


def check_model(officer, rig):
    triangles = 0
    for obj in officer.meshes:
        assert len(obj.data.polygons), obj.name
        assert all(polygon.area > 1e-9 for polygon in obj.data.polygons), obj.name
        obj.data.calc_loop_triangles()
        triangles += len(obj.data.loop_triangles)
        for group in obj.vertex_groups:
            assert group.name in rig.data.bones, group.name
        for vertex in obj.data.vertices:
            assert abs(sum(group.weight for group in vertex.groups) - 1) < 1e-5, obj.name
    assert min(v.co.z for obj in officer.meshes for v in obj.data.vertices) == 0
    print(f"Checked {len(officer.meshes)} mesh parts, {triangles} triangles and {len(rig.data.bones)} bones.")


def save_files(officer, rig, portrait, output):
    scene = officer.scene
    scene.render.filepath = "//FellowOfficer.png"
    output.mkdir(parents=True, exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(output / "FellowOfficer.blend"))

    rig.hide_set(False)
    bpy.ops.object.select_all(action="DESELECT")
    copies = []
    for obj in officer.meshes:
        copy = obj.copy()
        copy.data = obj.data.copy()
        officer.root.objects.link(copy)
        copy.select_set(True)
        copies.append(copy)
    export_mesh = copies[0]
    bpy.context.view_layer.objects.active = export_mesh
    bpy.ops.object.join()
    export_mesh.name = "Fellow Officer Mesh"
    rig.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=str(output / "FellowOfficer.fbx"), use_selection=True,
        object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
        add_leaf_bones=False, bake_anim=False,
    )
    bpy.data.objects.remove(export_mesh, do_unlink=True)

    # Pose only the preview. The saved source and FBX stay in the T-pose.
    for side, suffix in ((1, "L"), (-1, "R")):
        rotate_bone(rig, f"UpperArm.{suffix}", (0, 1, 0), side * 70)
        rotate_bone(rig, f"LowerArm.{suffix}", (0, 0, 1), -side * 9)
    rotate_bone(rig, "Head", (0, 0, 1), -5)
    bpy.context.view_layer.update()
    scene.render.filepath = str(output / "FellowOfficer.png")
    bpy.ops.render.render(write_still=True)
    scene.camera = portrait
    scene.render.resolution_x = 800
    scene.render.resolution_y = 800
    scene.render.filepath = str(output / "FellowOfficer_Face.png")
    bpy.ops.render.render(write_still=True)


def main():
    if bpy.app.background:
        output = Path(__file__).resolve().parent
        filenames = ("FellowOfficer.blend", "FellowOfficer.fbx", "FellowOfficer.png",
                     "FellowOfficer_Face.png")
        options = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
        if "--overwrite" not in options and any((output / name).exists() for name in filenames):
            raise FileExistsError(
                "Output already exists. Run a copy of the script in a new folder, "
                "or pass -- --overwrite to replace the existing outputs."
            )
    officer = Officer(create_scene())
    officer.uniform()
    officer.head()
    rig = officer.rig()
    portrait = set_up_preview(officer)
    set_viewport()
    check_model(officer, rig)
    rig.select_set(False)
    rig.hide_set(True)
    if bpy.app.background:
        save_files(officer, rig, portrait, output)


if __name__ == "__main__":
    main()
